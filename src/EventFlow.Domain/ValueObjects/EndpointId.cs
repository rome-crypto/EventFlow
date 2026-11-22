namespace EventFlow.Domain.ValueObjects;

public readonly record struct EndpointId : IStronglyTypedId
{
    public Guid Value { get; }

    private EndpointId(Guid value)
    {
        Value = value;
    }

    public static EndpointId New()
        => new(Guid.NewGuid());

    public static EndpointId From(Guid value)
    {
        if (value == Guid.Empty)
            throw new ArgumentException("EndpointId cannot be empty.");

        return new EndpointId(value);
    }

    public override string ToString() => Value.ToString();
}