using System.Globalization;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using EventFlow.Application.Abstractions;

namespace EventFlow.Worker;

internal sealed class HttpWebhookSender(
    IReadOnlyDictionary<(Guid TenantId, Guid EndpointId), WebhookReceiver> receivers,
    TimeSpan timeout,
    TimeProvider clock) : IWebhookSender, IDisposable
{
    private readonly HttpClient client = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        UseProxy = false,
        UseCookies = false,
        MaxResponseDrainSize = 0,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5)
    }) { Timeout = timeout };

    public bool IsApproved(Guid tenantId, Guid endpointId, string url) =>
        FindReceiver(tenantId, endpointId, url) is not null;

    public async Task<WebhookResponse> SendAsync(WebhookRequest request, CancellationToken cancellationToken)
    {
        var receiver = FindReceiver(request.TenantId, request.EndpointId, request.Url)
            ?? throw new HttpRequestException("Webhook receiver is not approved by the operator.");
        var payload = Encoding.UTF8.GetBytes(request.Payload);
        var timestamp = clock.GetUtcNow().ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture);
        var deliveryId = request.DeliveryId.ToString("D");
        var attemptId = request.AttemptId.ToString("D");
        using var mac = IncrementalHash.CreateHMAC(HashAlgorithmName.SHA256, receiver.Secret);
        mac.AppendData(Encoding.ASCII.GetBytes($"{timestamp}.{deliveryId}.{attemptId}."));
        mac.AppendData(payload);
        var signature = Convert.ToHexStringLower(mac.GetHashAndReset());

        using var message = new HttpRequestMessage(HttpMethod.Post, receiver.Url)
        {
            Content = new ByteArrayContent(payload)
        };
        message.Content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
        message.Headers.Add("X-EventFlow-Delivery-Id", deliveryId);
        message.Headers.Add("X-EventFlow-Attempt-Id", attemptId);
        message.Headers.Add("X-EventFlow-Timestamp", timestamp);
        message.Headers.Add("X-EventFlow-Signature", $"v1={signature}");
        using var response = await client.SendAsync(
            message, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        var status = (int)response.StatusCode;
        if (status is < 100 or > 599)
            throw new HttpRequestException("Webhook returned an invalid HTTP status.");

        var retryAfter = response.Headers.RetryAfter;
        var delay = retryAfter?.Delta ?? (retryAfter?.Date - clock.GetUtcNow());
        return new WebhookResponse(status, delay);
    }

    public void Dispose() => client.Dispose();

    private WebhookReceiver? FindReceiver(Guid tenantId, Guid endpointId, string url) =>
        receivers.TryGetValue((tenantId, endpointId), out var receiver) &&
        WebhookReceiver.TryGetHttpsUrl(url, out var registeredUrl) &&
        string.Equals(registeredUrl!.AbsoluteUri, receiver.Url.AbsoluteUri, StringComparison.Ordinal)
            ? receiver : null;
}
