using EventFlow.Application.Abstractions.Persistence;
using EventFlow.Domain.Entities;
using EventFlow.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace EventFlow.Infrastructure.Persistence.Repositories;

public sealed class DeliveryRepository(
    EventFlowDbContext dbContext) : IDeliveryRepository
{
    public Task<Delivery?> GetByIdAsync(
        TenantId tenantId,
        DeliveryId deliveryId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Deliveries
            .Include(delivery => delivery.Attempts)
            .SingleOrDefaultAsync(
                delivery =>
                    delivery.Id == deliveryId &&
                    delivery.TenantId == tenantId,
                cancellationToken);
    }

    public async Task AddAsync(
        Delivery delivery,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(delivery);

        await dbContext.Deliveries.AddAsync(
            delivery,
            cancellationToken);
    }
}