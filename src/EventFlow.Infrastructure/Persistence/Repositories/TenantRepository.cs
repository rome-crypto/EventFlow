using EventFlow.Application.Abstractions.Persistence;
using EventFlow.Domain.Entities;
using EventFlow.Domain.ValueObjects;
using EventFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EventFlow.Infrastructure.Persistence.Repositories;

public sealed class TenantRepository(
    EventFlowDbContext dbContext) : ITenantRepository
{
    public Task<Tenant?> GetByIdAsync(
        TenantId id,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Tenants
            .SingleOrDefaultAsync(
                tenant => tenant.Id == id,
                cancellationToken);
    }

    public async Task AddAsync(
        Tenant tenant,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(tenant);

        await dbContext.Tenants.AddAsync(
            tenant,
            cancellationToken);
    }
}