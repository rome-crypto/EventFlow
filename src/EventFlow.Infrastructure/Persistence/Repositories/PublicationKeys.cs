using EventFlow.Application.Abstractions.Persistence;
using EventFlow.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace EventFlow.Infrastructure.Persistence.Repositories;

public sealed class PublicationKeys(EventFlowDbContext db) : IPublicationKeys
{
    public async Task LockAsync(TenantId tenantId, string key, CancellationToken cancellationToken)
    {
        if (db.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Publication keys must be locked within the publication transaction.");

        // A hash collision only serializes unrelated keys; lookup uses the exact tenant and key.
        var scope = $"eventflow:publication:{tenantId.Value:D}:{key}";
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({scope}, 0))", cancellationToken);
    }

    public Task<PublicationKey?> FindAsync(TenantId tenantId, string key, CancellationToken cancellationToken) =>
        db.PublicationKeys.AsNoTracking().SingleOrDefaultAsync(
            publication => publication.TenantId == tenantId && publication.Key == key, cancellationToken);

    public async Task AddAsync(PublicationKey publication, CancellationToken cancellationToken)
    {
        await db.PublicationKeys.AddAsync(publication, cancellationToken);
    }
}
