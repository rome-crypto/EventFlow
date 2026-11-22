using EventFlow.Domain.Common;
using EventFlow.Domain.Events.DomainEvents;
using EventFlow.Domain.ValueObjects;

namespace EventFlow.Domain.Entities;

public sealed class Event : AggregateRoot<EventId>
{
    private Event() { }

    public TenantId TenantId { get; private set; }

    public EventType EventType { get; private set; } = null!;

    public DeliveryPayload Payload { get; private set; } = null!;

    public DateTimeOffset OccurredAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    private Event(
        EventId id,
        TenantId tenantId,
        EventType eventType,
        DeliveryPayload payload,
        DateTimeOffset occurredAt,
        DateTimeOffset createdAt)
        : base(id)
    {
        TenantId = tenantId;
        EventType = eventType;
        Payload = payload;
        OccurredAt = occurredAt.ToUniversalTime();
        CreatedAt = createdAt.ToUniversalTime();
    }

    public static Event Create(
        TenantId tenantId,
        EventType eventType,
        DeliveryPayload payload,
        DateTimeOffset occurredAt,
        DateTimeOffset createdAt)
    {
        if (tenantId.Value == Guid.Empty)
            throw new ArgumentException("TenantId cannot be empty.");

        ArgumentNullException.ThrowIfNull(eventType);
        ArgumentNullException.ThrowIfNull(payload);

        var @event = new Event(
            EventId.New(),
            tenantId,
            eventType,
            payload,
            occurredAt,
            createdAt);

        @event.RaiseDomainEvent(
            new EventReceived(
                @event.Id,
                @event.TenantId,
                @event.EventType.Value,
                @event.CreatedAt));

        return @event;
    }
}