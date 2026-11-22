namespace EventFlow.Domain.ValueObjects;

public readonly record struct TenantId : IStronglyTypedId
{
    public Guid Value { get; }

    private TenantId(Guid value)
    {
        Value = value;
    }

    public static TenantId New()
        => new(Guid.NewGuid());

    public static TenantId From(Guid value)
    {
        if (value == Guid.Empty)
            throw new ArgumentException("TenantId cannot be empty.");

        return new TenantId(value);
    }

    public override string ToString() => Value.ToString();
}