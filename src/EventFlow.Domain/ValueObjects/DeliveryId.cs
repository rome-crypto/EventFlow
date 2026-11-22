namespace EventFlow.Domain.ValueObjects;

public readonly record struct DeliveryId : IStronglyTypedId
{
    public Guid Value { get; }

    private DeliveryId(Guid value)
    {
        Value = value;
    }

    public static DeliveryId New()
        => new(Guid.NewGuid());

    public static DeliveryId From(Guid value)
    {
        if (value == Guid.Empty)
            throw new ArgumentException("DeliveryId cannot be empty.");

        return new DeliveryId(value);
    }

    public override string ToString() => Value.ToString();
}