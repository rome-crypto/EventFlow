using EventFlow.Application.Abstractions.Persistence;
using EventFlow.Domain.Entities;
using EventFlow.Domain.ValueObjects;
using EventFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace EventFlow.Infrastructure.Persistence.Repositories;

public sealed class EndpointRepository(EventFlowDbContext dbContext) : IEndpointRepository
{
    public Task<Endpoint?> GetByIdAsync(
        TenantId tenantId,
        EndpointId endpointId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Endpoints.SingleOrDefaultAsync(
            endpoint =>
                endpoint.Id == endpointId &&
                endpoint.TenantId == tenantId &&
                !endpoint.IsDeleted,
            cancellationToken);
    }

    public async Task<IReadOnlyList<Endpoint>> ListAsync(
        TenantId tenantId,
        CancellationToken cancellationToken = default,
        int offset = 0, int? limit = null)
    {
        var endpoints = dbContext.Endpoints
            .Where(endpoint =>
                endpoint.TenantId == tenantId &&
                !endpoint.IsDeleted)
            .OrderByDescending(endpoint => endpoint.CreatedAt)
            .ThenByDescending(endpoint => endpoint.Id)
            .Skip(offset);
        if (limit is { } count)
            endpoints = endpoints.Take(count);

        return await endpoints.ToListAsync(cancellationToken);
    }

    public async Task AddAsync(
        Endpoint endpoint,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(endpoint);

        await dbContext.Endpoints.AddAsync(endpoint, cancellationToken);
    }
}
