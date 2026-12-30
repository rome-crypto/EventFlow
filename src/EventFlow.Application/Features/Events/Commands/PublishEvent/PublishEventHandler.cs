using System.Security.Cryptography;
using System.Text.Json;
using EventFlow.Application.Abstractions.Persistence;
using EventFlow.Application.Common;
using EventFlow.Domain.Entities;
using EventFlow.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace EventFlow.Application.Features.Events.Commands.PublishEvent;

public sealed class PublishEventHandler(
    ITenantRepository tenantRepository,
    IEventRepository eventRepository,
    IEndpointRepository endpointRepository,
    IDeliveryRepository deliveryRepository,
    IDeliveryOutbox outbox,
    IPublicationKeys publicationKeys,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ILogger<PublishEventHandler>? logger = null)
{
    public const int MaxIdempotencyKeyLength = 128;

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

        var key = command.IdempotencyKey;
        if (key is not null && (key.Length is 0 or > MaxIdempotencyKeyLength ||
            key.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('-' or '_' or '.' or ':'))))
        {
            return ApplicationResult<EventDto>.Failure(ErrorCodes.Validation,
                "Idempotency-Key must have 1–128 ASCII letters, digits, or characters from -_.:.");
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

        var requestHash = key is null ? null : SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(
            new { eventType = eventType.Value, payload = payload.Json, occurredAt = command.OccurredAt?.ToUniversalTime() }));
        ApplicationResult<EventDto>? replay = null;
        await unitOfWork.ExecuteInTransactionAsync(
            async transactionToken =>
            {
                if (key is not null)
                {
                    await publicationKeys.LockAsync(tenantId, key, transactionToken);
                    var existing = await publicationKeys.FindAsync(tenantId, key, transactionToken);
                    if (existing is not null)
                    {
                        replay = await ReplayAsync(existing, requestHash!, transactionToken);
                        return;
                    }

                    await publicationKeys.AddAsync(
                        new PublicationKey(tenantId, key, @event.Id, requestHash!), transactionToken);
                }

                await eventRepository.AddAsync(
                    @event,
                    transactionToken);

                foreach (var delivery in deliveries)
                {
                    await deliveryRepository.AddAsync(
                        delivery,
                        transactionToken);
                    await outbox.AddAsync(
                        new DeliveryOutboxMessage(delivery.Id, tenantId, now),
                        transactionToken);
                }

                await unitOfWork.SaveChangesAsync(transactionToken);
            },
            cancellationToken);

        if (replay is not null)
            return replay;

        logger?.LogInformation(
            "Published event {EventId} for tenant {TenantId} with {DeliveryCount} deliveries",
            @event.Id.Value, tenantId.Value, deliveries.Count);
        return Accepted(@event);
    }

    private async Task<ApplicationResult<EventDto>> ReplayAsync(
        PublicationKey existing, byte[] requestHash, CancellationToken cancellationToken)
    {
        if (!CryptographicOperations.FixedTimeEquals(existing.RequestHash, requestHash))
        {
            return ApplicationResult<EventDto>.Failure(ErrorCodes.IdempotencyConflict,
                "This Idempotency-Key was already used for a different request.");
        }

        var original = await eventRepository.GetByIdAsync(existing.TenantId, existing.EventId, cancellationToken)
            ?? throw new InvalidOperationException("The publication key references a missing event.");
        return Accepted(original);
    }

    private static ApplicationResult<EventDto> Accepted(Event @event) =>
        ApplicationResult<EventDto>.Success(new EventDto(
            @event.Id.Value, @event.TenantId.Value, @event.EventType.Value, @event.Payload.Json,
            @event.OccurredAt, @event.CreatedAt));
}
