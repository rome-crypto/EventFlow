using EventFlow.Domain.ValueObjects;

namespace EventFlow.Domain.Events.DomainEvents;

public sealed class DeliveryExhausted : DomainEvent
{
    public DeliveryId DeliveryId { get; }
    public int AttemptCount { get; }
    public string LastError { get; }

    public DeliveryExhausted(
        DeliveryId deliveryId,
        int attemptCount,
        string lastError,
        DateTimeOffset occurredAt)
        : base(occurredAt)
    {
        DeliveryId = deliveryId;
        AttemptCount = attemptCount;
        LastError = lastError;
    }
}