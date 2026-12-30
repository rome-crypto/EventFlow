using EventFlow.Application.Abstractions.Persistence;
using EventFlow.Application.Common;

namespace EventFlow.Application.Features.Deliveries.Queries.GetDelivery;

public sealed record GetDeliveryQuery(Guid TenantId, Guid DeliveryId);

public sealed class GetDeliveryHandler(ITenantRepository tenants, IDeliveryRepository deliveries)
{
    private readonly DeliveryLookup _lookup = new(tenants, deliveries);

    public Task<ApplicationResult<DeliveryDto>> HandleAsync(
        GetDeliveryQuery query, CancellationToken cancellationToken = default) =>
        _lookup.ReadAsync(query.TenantId, query.DeliveryId, DeliveryDto.From, cancellationToken);
}
