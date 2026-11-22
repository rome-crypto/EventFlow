using EventFlow.Domain.ValueObjects;

namespace EventFlow.Domain.Events.DomainEvents;

public sealed class DeliveryFailed : DomainEvent
{
    public DeliveryId DeliveryId { get; }
    public DeliveryAttemptId AttemptId { get; }
    public int AttemptNumber { get; }
    public string ErrorMessage { get; }
    public int? HttpStatusCode { get; }

    public DeliveryFailed(
        DeliveryId deliveryId,
        DeliveryAttemptId attemptId,
        int attemptNumber,
        string errorMessage,
        int? httpStatusCode,
        DateTimeOffset occurredAt)
        : base(occurredAt)
    {
        DeliveryId = deliveryId;
        AttemptId = attemptId;
        AttemptNumber = attemptNumber;
        ErrorMessage = errorMessage;
        HttpStatusCode = httpStatusCode;
    }
}