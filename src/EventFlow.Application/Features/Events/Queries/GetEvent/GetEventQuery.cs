namespace EventFlow.Application.Features.Events.Queries.GetEvent;

public sealed record GetEventQuery(
    Guid TenantId,
    Guid EventId);