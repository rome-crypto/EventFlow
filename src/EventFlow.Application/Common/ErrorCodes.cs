namespace EventFlow.Application.Common;

public static class ErrorCodes
{
    public const string TenantNotFound = "tenant.not_found";
    public const string EndpointNotFound = "endpoint.not_found";
    public const string EventNotFound = "event.not_found";
    public const string IdempotencyConflict = "event.idempotency_conflict";
    public const string DeliveryNotFound = "delivery.not_found";
    public const string ReplayConflict = "delivery.replay_conflict";
    public const string Validation = "validation";
}
