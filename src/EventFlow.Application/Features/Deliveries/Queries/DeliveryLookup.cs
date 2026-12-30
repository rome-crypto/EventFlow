using EventFlow.Application.Abstractions.Persistence;
using EventFlow.Application.Common;
using EventFlow.Domain.Entities;
using EventFlow.Domain.ValueObjects;

namespace EventFlow.Application.Features.Deliveries.Queries;

internal sealed class DeliveryLookup(
    ITenantRepository tenants,
    IDeliveryRepository deliveries)
{
    public async Task<ApplicationResult<T>> ReadAsync<T>(
        Guid tenantId, Guid deliveryId, Func<Delivery, T> project,
        CancellationToken cancellationToken)
    {
        if (tenantId == Guid.Empty || deliveryId == Guid.Empty)
            return ApplicationResult<T>.Failure(
                ErrorCodes.Validation, "TenantId and DeliveryId cannot be empty.");

        var owner = TenantId.From(tenantId);
        if (await tenants.GetByIdAsync(owner, cancellationToken) is null)
            return ApplicationResult<T>.Failure(
                ErrorCodes.TenantNotFound, "Tenant was not found.");

        var delivery = await deliveries.GetByIdAsync(
            owner, DeliveryId.From(deliveryId), cancellationToken);

        return delivery is null
            ? ApplicationResult<T>.Failure(ErrorCodes.DeliveryNotFound, "Delivery was not found.")
            : ApplicationResult<T>.Success(project(delivery));
    }
}
