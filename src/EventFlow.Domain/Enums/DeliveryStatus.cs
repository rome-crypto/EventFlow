namespace EventFlow.Domain.Enums;

public enum DeliveryStatus
{
    Pending,
    InProgress,
    RetryScheduled,
    Succeeded,
    DeadLetter
}