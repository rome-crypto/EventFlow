namespace EventFlow.Application.Features.Events;

public sealed record EventDto(
    Guid Id,
    Guid TenantId,
    string EventType,
    string Payload,
    DateTimeOffset OccurredAt,
    DateTimeOffset CreatedAt);