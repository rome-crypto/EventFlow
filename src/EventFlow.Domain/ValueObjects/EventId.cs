namespace EventFlow.Domain.ValueObjects;

public readonly record struct EventId : IStronglyTypedId
{
    public Guid Value { get; }

    private EventId(Guid value)
    {
        Value = value;
    }

    public static EventId New()
        => new(Guid.NewGuid());

    public static EventId From(Guid value)
    {
        if (value == Guid.Empty)
            throw new ArgumentException("EventId cannot be empty.");

        return new EventId(value);
    }

    public override string ToString() => Value.ToString();
}