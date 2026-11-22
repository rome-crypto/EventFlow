namespace EventFlow.Domain.ValueObjects;

public readonly record struct DeliveryAttemptId : IStronglyTypedId
{
    public Guid Value { get; }

    private DeliveryAttemptId(Guid value)
    {
        Value = value;
    }

    public static DeliveryAttemptId New()
        => new(Guid.NewGuid());

    public static DeliveryAttemptId From(Guid value)
    {
        if (value == Guid.Empty)
            throw new ArgumentException("DeliveryAttemptId cannot be empty.");

        return new DeliveryAttemptId(value);
    }

    public override string ToString() => Value.ToString();
}