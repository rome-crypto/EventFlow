using EventFlow.Domain.ValueObjects;

namespace EventFlow.Domain.Entities;

public sealed class DeliveryReplay
{
    internal DeliveryReplay(DeliveryId deliveryId, TenantId tenantId, int attemptsBeforeReplay,
        string requestedByKeyId, DateTimeOffset requestedAt)
    {
        DeliveryId = deliveryId;
        TenantId = tenantId;
        AttemptsBeforeReplay = attemptsBeforeReplay;
        RequestedByKeyId = requestedByKeyId;
        RequestedAt = requestedAt.ToUniversalTime();
    }

    public DeliveryId DeliveryId { get; }
    public TenantId TenantId { get; }
    public int AttemptsBeforeReplay { get; }
    public string RequestedByKeyId { get; }
    public DateTimeOffset RequestedAt { get; }
}
