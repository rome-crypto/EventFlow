using EventFlow.Domain.ValueObjects;

namespace EventFlow.Domain.Events.DomainEvents;

public sealed class DeliveryCreated : DomainEvent
{
    public DeliveryId DeliveryId { get; }
    public TenantId TenantId { get; }
    public EventId EventId { get; }
    public EndpointId EndpointId { get; }

    public DeliveryCreated(
        DeliveryId deliveryId,
        TenantId tenantId,
        EventId eventId,
        EndpointId endpointId,
        DateTimeOffset occurredAt)
        : base(occurredAt)
    {
        DeliveryId = deliveryId;
        TenantId = tenantId;
        EventId = eventId;
        EndpointId = endpointId;
    }
}