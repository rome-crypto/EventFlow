using EventFlow.Domain.ValueObjects;

namespace EventFlow.Application.Abstractions.Persistence;

public sealed class DeliveryOutboxMessage(
    DeliveryId deliveryId, TenantId tenantId, DateTimeOffset createdAt)
{
    public DeliveryId DeliveryId { get; } = deliveryId;
    public TenantId TenantId { get; } = tenantId;
    public DateTimeOffset CreatedAt { get; } = createdAt;
    public DateTimeOffset? PublishedAt { get; private set; }
}
