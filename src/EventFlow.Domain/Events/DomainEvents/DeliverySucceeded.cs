using EventFlow.Domain.ValueObjects;

namespace EventFlow.Domain.Events.DomainEvents;

public sealed class DeliverySucceeded : DomainEvent
{
    public DeliveryId DeliveryId { get; }
    public DeliveryAttemptId AttemptId { get; }
    public int AttemptNumber { get; }
    public int HttpStatusCode { get; }

    public DeliverySucceeded(
        DeliveryId deliveryId,
        DeliveryAttemptId attemptId,
        int attemptNumber,
        int httpStatusCode,
        DateTimeOffset occurredAt)
        : base(occurredAt)
    {
        DeliveryId = deliveryId;
        AttemptId = attemptId;
        AttemptNumber = attemptNumber;
        HttpStatusCode = httpStatusCode;
    }
}