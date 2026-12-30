using EventFlow.Domain.Entities;
using EventFlow.Domain.Enums;
using EventFlow.Domain.ValueObjects;

namespace EventFlow.Application.Abstractions.Persistence;

public interface IDeliveryRepository
{
    Task<IReadOnlyList<Delivery>> ListAsync(
        TenantId tenantId, int offset, int limit,
        CancellationToken cancellationToken = default,
        EventId? eventId = null, DeliveryStatus? status = null);

    Task<Delivery?> GetByIdAsync(
        TenantId tenantId,
        DeliveryId deliveryId,
        CancellationToken cancellationToken = default);

    Task AddAsync(
        Delivery delivery,
        CancellationToken cancellationToken = default);
}
