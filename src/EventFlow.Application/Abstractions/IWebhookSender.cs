namespace EventFlow.Application.Abstractions;

public sealed record WebhookRequest(
    Guid TenantId, Guid EndpointId, Guid DeliveryId, Guid AttemptId, string Url, string Payload);

public interface IWebhookSender
{
    // Local policy check; must not perform network I/O while the delivery is locked.
    bool IsApproved(Guid tenantId, Guid endpointId, string url);

    // Return the HTTP status. Transport failures throw HttpRequestException.
    Task<int> SendAsync(WebhookRequest request, CancellationToken cancellationToken);
}
