using EventFlow.Application.Abstractions.Persistence;
using EventFlow.Application.Common;
using EventFlow.Domain.Entities;
using EventFlow.Domain.ValueObjects;

namespace EventFlow.Application.Features.Events.Commands.PublishEvent;

public sealed class PublishEventHandler(
    ITenantRepository tenantRepository,
    IEventRepository eventRepository,
    IEndpointRepository endpointRepository,
    IDeliveryRepository deliveryRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<ApplicationResult<EventDto>> HandleAsync(
        PublishEventCommand command,
        CancellationToken cancellationToken = default)
    {
        if (command.TenantId == Guid.Empty)
        {
            return ApplicationResult<EventDto>.Failure(
                ErrorCodes.Validation,
                "TenantId cannot be empty.");
        }

        EventType eventType;
        DeliveryPayload payload;

        try
        {
            eventType = EventType.Create(command.EventType);
            payload = DeliveryPayload.Create(command.Payload);
        }
        catch (ArgumentException exception)
        {
            return ApplicationResult<EventDto>.Failure(
                ErrorCodes.Validation,
                exception.Message);
        }

        var tenantId = TenantId.From(command.TenantId);

        var tenant = await tenantRepository.GetByIdAsync(
            tenantId,
            cancellationToken);

        if (tenant is null)
        {
            return ApplicationResult<EventDto>.Failure(
                ErrorCodes.TenantNotFound,
                "Tenant was not found.");
        }

        var endpoints = await endpointRepository.ListAsync(
            tenantId,
            cancellationToken);

        var activeEndpoints = endpoints
            .Where(endpoint => endpoint.IsActive && !endpoint.IsDeleted)
            .ToList();

        var now = timeProvider.GetUtcNow();

        var @event = Event.Create(
            tenantId,
            eventType,
            payload,
            command.OccurredAt ?? now,
            now);

        var deliveries = activeEndpoints
            .Select(endpoint => Delivery.Create(
                tenantId,
                @event.Id,
                endpoint.Id,
                now))
            .ToList();

        await unitOfWork.ExecuteInTransactionAsync(
            async transactionToken =>
            {
                await eventRepository.AddAsync(
                    @event,
                    transactionToken);

                foreach (var delivery in deliveries)
                {
                    await deliveryRepository.AddAsync(
                        delivery,
                        transactionToken);
                }

                await unitOfWork.SaveChangesAsync(transactionToken);
            },
            cancellationToken);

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