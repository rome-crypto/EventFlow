using System.Text.Json;
using EventFlow.Domain.Common;

namespace EventFlow.Domain.ValueObjects;

public sealed class DeliveryPayload : ValueObject
{
    public string Json { get; }

    private DeliveryPayload(string json)
    {
        Json = json;
    }

    public static DeliveryPayload Create(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            throw new ArgumentException(
                "Delivery payload cannot be empty.",
                nameof(json));

        try
        {
            using var document = JsonDocument.Parse(json);

            return new DeliveryPayload(json);
        }
        catch (JsonException exception)
        {
            throw new ArgumentException(
                "Delivery payload must contain valid JSON.",
                nameof(json),
                exception);
        }
    }

    protected override IEnumerable<object?> GetEqualityComponents()
    {
        yield return Json;
    }

    public override string ToString() => Json;
}