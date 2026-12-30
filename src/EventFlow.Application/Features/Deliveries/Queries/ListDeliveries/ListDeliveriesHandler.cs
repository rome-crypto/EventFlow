using EventFlow.Application.Abstractions.Persistence;
using EventFlow.Application.Common;
using EventFlow.Domain.Enums;
using EventFlow.Domain.ValueObjects;

namespace EventFlow.Application.Features.Deliveries.Queries.ListDeliveries;

public sealed record ListDeliveriesQuery(
    Guid TenantId, int Offset = 0, int Limit = 50, Guid? EventId = null, string? Status = null);

public sealed class ListDeliveriesHandler(IDeliveryRepository deliveries)
{
    public async Task<ApplicationResult<IReadOnlyList<DeliveryDto>>> HandleAsync(
        ListDeliveriesQuery query, CancellationToken cancellationToken = default)
    {
        if (query.TenantId == Guid.Empty || query.Offset < 0 || query.Limit is < 1 or > 100)
            return ApplicationResult<IReadOnlyList<DeliveryDto>>.Failure(
                ErrorCodes.Validation,
                "TenantId is required, Offset must be non-negative and Limit must be between 1 and 100.");

        if (query.EventId == Guid.Empty)
            return ApplicationResult<IReadOnlyList<DeliveryDto>>.Failure(
                ErrorCodes.Validation, "EventId cannot be empty.");

        DeliveryStatus? status = null;
        if (query.Status is { } filter)
        {
            if (!Enum.TryParse<DeliveryStatus>(filter, ignoreCase: true, out var parsed) ||
                !string.Equals(filter, parsed.ToString(), StringComparison.OrdinalIgnoreCase) ||
                !Enum.IsDefined(parsed))
            {
                return ApplicationResult<IReadOnlyList<DeliveryDto>>.Failure(
                    ErrorCodes.Validation, "Unknown delivery status.");
            }
            status = parsed;
        }

        var page = await deliveries.ListAsync(
            TenantId.From(query.TenantId), query.Offset, query.Limit, cancellationToken,
            query.EventId is { } eventId ? EventId.From(eventId) : null, status);

        return ApplicationResult<IReadOnlyList<DeliveryDto>>.Success(
            page.Select(DeliveryDto.From).ToArray());
    }
}
