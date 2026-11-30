using EventFlow.Application.Abstractions.Persistence;
using EventFlow.Application.Common;
using EventFlow.Domain.ValueObjects;

namespace EventFlow.Application.Features.Events.Queries.GetEvent;

public sealed class GetEventHandler(
    ITenantRepository tenantRepository,
    IEventRepository eventRepository)
{
    public async Task<ApplicationResult<EventDto>> HandleAsync(
        GetEventQuery query,
        CancellationToken cancellationToken = default)
    {
        if (query.TenantId == Guid.Empty || query.EventId == Guid.Empty)
        {
            return ApplicationResult<EventDto>.Failure(
                ErrorCodes.Validation,
                "TenantId and EventId cannot be empty.");
        }

        var tenantId = TenantId.From(query.TenantId);
        var eventId = EventId.From(query.EventId);

        var tenant = await tenantRepository.GetByIdAsync(
            tenantId,
            cancellationToken);

        if (tenant is null)
        {
            return ApplicationResult<EventDto>.Failure(
                ErrorCodes.TenantNotFound,
                "Tenant was not found.");
        }

        var @event = await eventRepository.GetByIdAsync(
            tenantId,
            eventId,
            cancellationToken);

        if (@event is null)
        {
            return ApplicationResult<EventDto>.Failure(
                ErrorCodes.EventNotFound,
                "Event was not found.");
        }

        return ApplicationResult<EventDto>.Success(
            new EventDto(
                @event.Id.Value,
                @event.TenantId.Value,
                @event.EventType.Value,
                @event.Payload.Json,
                @event.OccurredAt,
                @event.CreatedAt));
    }
}