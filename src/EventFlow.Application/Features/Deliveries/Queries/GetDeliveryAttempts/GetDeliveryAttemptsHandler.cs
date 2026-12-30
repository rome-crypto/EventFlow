using EventFlow.Application.Abstractions.Persistence;
using EventFlow.Application.Common;

namespace EventFlow.Application.Features.Deliveries.Queries.GetDeliveryAttempts;

public sealed record GetDeliveryAttemptsQuery(Guid TenantId, Guid DeliveryId);

public sealed class GetDeliveryAttemptsHandler(ITenantRepository tenants, IDeliveryRepository deliveries)
{
    private readonly DeliveryLookup _lookup = new(tenants, deliveries);

    public Task<ApplicationResult<IReadOnlyList<DeliveryAttemptDto>>> HandleAsync(
        GetDeliveryAttemptsQuery query, CancellationToken cancellationToken = default) =>
        _lookup.ReadAsync<IReadOnlyList<DeliveryAttemptDto>>(query.TenantId, query.DeliveryId,
            d => d.Attempts.OrderBy(a => a.AttemptNumber)
                .Select(a => new DeliveryAttemptDto(
                    a.Id.Value, a.DeliveryId.Value, a.AttemptNumber, a.Status.ToString(),
                    a.StartedAt, a.CompletedAt, a.HttpStatusCode, a.Duration))
                .ToArray(),
            cancellationToken);
}
