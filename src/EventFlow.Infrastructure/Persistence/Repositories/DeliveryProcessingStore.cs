using EventFlow.Application.Abstractions.Persistence;
using EventFlow.Application.Features.Deliveries.Commands.ProcessDelivery;
using EventFlow.Domain.Entities;
using EventFlow.Domain.Enums;
using EventFlow.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace EventFlow.Infrastructure.Persistence.Repositories;

public sealed class DeliveryProcessingStore(DbContextOptions<EventFlowDbContext> options)
    : IDeliveryProcessingStore
{
    public async Task<IReadOnlyList<DeliveryId>> FindDueAsync(
        TenantId tenantId, DateTimeOffset now, DateTimeOffset expiredBeforeOrAt,
        int limit, CancellationToken cancellationToken)
    {
        await using var db = new EventFlowDbContext(options);
        return await Recoverable(db, now, expiredBeforeOrAt, recoverPublishedPending: false)
            .Where(d => d.TenantId == tenantId)
            .OrderBy(d => d.NextAttemptAt ?? d.CreatedAt)
            .ThenBy(d => d.Id)
            .Select(d => d.Id)
            .Take(limit)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<ProcessDeliveryCommand>> FindRecoverableAsync(
        DateTimeOffset now, DateTimeOffset expiredBeforeOrAt, EndpointId[] approvedEndpoints,
        int limit, CancellationToken cancellationToken)
    {
        await using var db = new EventFlowDbContext(options);
        var candidates = await Recoverable(db, now, expiredBeforeOrAt, recoverPublishedPending: true)
            .Where(d => d.Status == DeliveryStatus.InProgress || approvedEndpoints.Contains(d.EndpointId))
            .OrderBy(d => d.NextAttemptAt ?? d.CreatedAt)
            .ThenBy(d => d.Id)
            .Select(d => new { d.TenantId, d.Id })
            .Take(limit)
            .ToListAsync(cancellationToken);

        return candidates.Select(d => new ProcessDeliveryCommand(d.TenantId.Value, d.Id.Value)).ToArray();
    }

    private static IQueryable<Delivery> Recoverable(
        EventFlowDbContext db, DateTimeOffset now, DateTimeOffset expiredBeforeOrAt,
        bool recoverPublishedPending) =>
        db.Deliveries.Where(d =>
            (d.Status == DeliveryStatus.InProgress &&
             d.Attempts.Any(a => a.AttemptNumber == d.AttemptCount &&
                 a.Status == DeliveryAttemptStatus.InProgress && a.StartedAt <= expiredBeforeOrAt)) ||
            (((d.Status == DeliveryStatus.RetryScheduled && d.NextAttemptAt <= now) ||
              (recoverPublishedPending && d.Status == DeliveryStatus.Pending &&
               db.DeliveryOutbox.Any(m => m.DeliveryId == d.Id && m.PublishedAt <= expiredBeforeOrAt))) &&
             db.Endpoints.Any(e => e.TenantId == d.TenantId && e.Id == d.EndpointId &&
                 e.IsActive && !e.IsDeleted)));

    public async Task<T> WithLockAsync<T>(
        TenantId tenantId,
        DeliveryId deliveryId,
        Func<Delivery?, IEventRepository, IEndpointRepository, CancellationToken, Task<T>> operation,
        CancellationToken cancellationToken)
    {
        await using var db = new EventFlowDbContext(options);
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var rows = await db.Deliveries.FromSql($"""
            SELECT * FROM deliveries
            WHERE "TenantId" = {tenantId.Value} AND "Id" = {deliveryId.Value}
            FOR UPDATE
            """).ToListAsync(cancellationToken);
        var delivery = rows.SingleOrDefault();
        // Read attempts after acquiring the lock: a competing transaction may have just committed.
        if (delivery is not null)
            await db.Entry(delivery).Collection(d => d.Attempts).LoadAsync(cancellationToken);

        var result = await operation(delivery, new EventRepository(db),
            new EndpointRepository(db), cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return result;
    }
}
