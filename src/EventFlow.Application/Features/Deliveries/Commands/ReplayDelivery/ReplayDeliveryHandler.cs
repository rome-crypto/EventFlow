using EventFlow.Application.Abstractions.Persistence;
using EventFlow.Application.Common;
using EventFlow.Domain.Enums;
using EventFlow.Domain.ValueObjects;

namespace EventFlow.Application.Features.Deliveries.Commands.ReplayDelivery;

public sealed record ReplayDeliveryCommand(
    Guid TenantId, Guid DeliveryId, int ExpectedAttemptCount, string RequestedByKeyId);

public sealed class ReplayDeliveryHandler(IDeliveryProcessingStore store, TimeProvider clock)
{
    public async Task<ApplicationResult<DeliveryDto>> HandleAsync(
        ReplayDeliveryCommand command, CancellationToken cancellationToken = default)
    {
        if (command.TenantId == Guid.Empty || command.DeliveryId == Guid.Empty ||
            command.ExpectedAttemptCount < 1 || string.IsNullOrWhiteSpace(command.RequestedByKeyId))
        {
            return ApplicationResult<DeliveryDto>.Failure(
                ErrorCodes.Validation, "A delivery and a positive expectedAttemptCount are required.");
        }

        return await store.WithLockAsync(
            TenantId.From(command.TenantId), DeliveryId.From(command.DeliveryId),
            async (delivery, _, endpoints, token) =>
            {
                if (delivery is null)
                    return ApplicationResult<DeliveryDto>.Failure(ErrorCodes.DeliveryNotFound, "Delivery was not found.");

                if (delivery.Status != DeliveryStatus.DeadLetter || delivery.AttemptCount != command.ExpectedAttemptCount)
                    return ApplicationResult<DeliveryDto>.Failure(ErrorCodes.ReplayConflict,
                        "The delivery must be in DeadLetter with the expected number of attempts.");

                var endpoint = await endpoints.GetByIdAsync(delivery.TenantId, delivery.EndpointId, token);
                if (endpoint is not { IsActive: true, IsDeleted: false })
                    return ApplicationResult<DeliveryDto>.Failure(ErrorCodes.ReplayConflict,
                        "The delivery endpoint is inactive or deleted.");

                delivery.ScheduleReplay(command.RequestedByKeyId, clock.GetUtcNow());
                return ApplicationResult<DeliveryDto>.Success(DeliveryDto.From(delivery));
            }, cancellationToken);
    }
}
