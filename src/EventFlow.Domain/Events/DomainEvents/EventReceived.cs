using EventFlow.Domain.ValueObjects;

namespace EventFlow.Domain.Events.DomainEvents;

public sealed class EventReceived : DomainEvent
{
    public EventId EventId { get; }
    public TenantId TenantId { get; }
    public string EventType { get; }

    public EventReceived(
        EventId eventId,
        TenantId tenantId,
        string eventType,
        DateTimeOffset occurredAt)
        : base(occurredAt)
    {
        EventId = eventId;
        TenantId = tenantId;
        EventType = eventType;
    }
}