namespace EventFlow.Domain.Events;

public abstract class DomainEvent : IDomainEvent
{
    public DateTimeOffset OccurredAt { get; }

    protected DomainEvent(DateTimeOffset occurredAt)
    {
        OccurredAt = occurredAt.ToUniversalTime();
    }
}