using EventFlow.Domain.Common;

namespace EventFlow.Domain.ValueObjects;

public sealed class EventType : ValueObject
{
    public const int MaxLength = 200;

    public string Value { get; }

    private EventType(string value)
    {
        Value = value;
    }

    public static EventType Create(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new ArgumentException("Event type cannot be empty.");

        var normalizedValue = value.Trim();

        if (normalizedValue.Length > MaxLength)
            throw new ArgumentException("Event type is too long.");

        return new EventType(normalizedValue);
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Value;
    }

    public override string ToString() => Value;
}