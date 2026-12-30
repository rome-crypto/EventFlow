namespace EventFlow.Application.Abstractions;

public sealed record WebhookRequest(
    Guid TenantId, Guid EndpointId, Guid DeliveryId, Guid AttemptId, string Url, string Payload);

public sealed record WebhookResponse(int StatusCode, TimeSpan? RetryAfter = null);

public interface IWebhookSender
{
    // Local policy check; must not perform network I/O while the delivery is locked.
    bool IsApproved(Guid tenantId, Guid endpointId, string url);

    // Return the HTTP status and parsed Retry-After delay when present. Transport failures throw HttpRequestException.
    Task<WebhookResponse> SendAsync(WebhookRequest request, CancellationToken cancellationToken);
}
