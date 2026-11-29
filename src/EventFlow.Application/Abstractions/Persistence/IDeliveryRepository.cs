using EventFlow.Domain.Entities;
using EventFlow.Domain.ValueObjects;

namespace EventFlow.Application.Abstractions.Persistence;

public interface IDeliveryRepository
{
    Task<Delivery?> GetByIdAsync(
        TenantId tenantId,
        DeliveryId deliveryId,
        CancellationToken cancellationToken = default);

    Task AddAsync(
        Delivery delivery,
        CancellationToken cancellationToken = default);
}