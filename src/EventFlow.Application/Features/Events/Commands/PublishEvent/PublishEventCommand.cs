namespace EventFlow.Application.Features.Events.Commands.PublishEvent;

public sealed record PublishEventCommand(
    Guid TenantId,
    string EventType,
    string Payload,
    DateTimeOffset? OccurredAt = null,
    string? IdempotencyKey = null);
