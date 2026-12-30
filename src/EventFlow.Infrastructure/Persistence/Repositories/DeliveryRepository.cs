using EventFlow.Application.Abstractions.Persistence;
using EventFlow.Domain.Entities;
using EventFlow.Domain.Enums;
using EventFlow.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace EventFlow.Infrastructure.Persistence.Repositories;

public sealed class DeliveryRepository(
    EventFlowDbContext dbContext) : IDeliveryRepository
{
    public async Task<IReadOnlyList<Delivery>> ListAsync(
        TenantId tenantId, int offset, int limit,
        CancellationToken cancellationToken = default,
        EventId? eventId = null, DeliveryStatus? status = null)
    {
        var deliveries = dbContext.Deliveries
            .AsNoTracking()
            .Where(d => d.TenantId == tenantId);
        if (eventId is { } eventFilter)
            deliveries = deliveries.Where(d => d.EventId == eventFilter);
        if (status is { } statusFilter)
            deliveries = deliveries.Where(d => d.Status == statusFilter);

        return await deliveries
            .OrderByDescending(d => d.CreatedAt)
            .ThenByDescending(d => d.Id)
            .Skip(offset)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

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
