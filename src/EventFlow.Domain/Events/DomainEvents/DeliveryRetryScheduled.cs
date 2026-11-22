using EventFlow.Domain.ValueObjects;

namespace EventFlow.Domain.Events.DomainEvents;

public sealed class DeliveryRetryScheduled : DomainEvent
{
    public DeliveryId DeliveryId { get; }
    public int AttemptNumber { get; }
    public DateTimeOffset NextAttemptAt { get; }

    public DeliveryRetryScheduled(
        DeliveryId deliveryId,
        int attemptNumber,
        DateTimeOffset nextAttemptAt,
        DateTimeOffset occurredAt)
        : base(occurredAt)
    {
        DeliveryId = deliveryId;
        AttemptNumber = attemptNumber;
        NextAttemptAt = nextAttemptAt.ToUniversalTime();
    }
}