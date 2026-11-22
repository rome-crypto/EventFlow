
namespace EventFlow.Domain.Entities;

public sealed class Event
{
    // Для создания объекта Entity Framework Core.
    private Event() { }

    public Guid Id { get; private set; }

    public Guid TenantId { get; private set; }

    public string EventType { get; private set; } = null!;

    // JSON хранится как строка.
    public string PayloadJson { get; private set; } = null!;

    public DateTimeOffset OccurredAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    private Event(
        Guid tenantId,
        string eventType,
        string payloadJson,
        DateTimeOffset occurredAt,
        DateTimeOffset createdAt)
    {
        Id = Guid.NewGuid();
        TenantId = tenantId;
        EventType = eventType;
        PayloadJson = payloadJson;
        OccurredAt = occurredAt.ToUniversalTime();
        CreatedAt = createdAt.ToUniversalTime();
    }

    public static Event Create(
        Guid tenantId,
        string eventType,
        string payloadJson,
        DateTimeOffset occurredAt,
        DateTimeOffset createdAt)
    {
        if (tenantId == Guid.Empty)
            throw new ArgumentException("TenantId cannot be empty.");

        if (string.IsNullOrWhiteSpace(eventType))
            throw new ArgumentException("EventType cannot be empty.");

        if (eventType.Length > 200)
            throw new ArgumentException("EventType is too long.");

        if (string.IsNullOrWhiteSpace(payloadJson))
            throw new ArgumentException("Payload cannot be empty.");

        return new Event(
            tenantId,
            eventType.Trim(),
            payloadJson,
            occurredAt,
            createdAt);
    }
}
