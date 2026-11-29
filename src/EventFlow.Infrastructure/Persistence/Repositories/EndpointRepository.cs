using EventFlow.Application.Abstractions.Persistence;
using EventFlow.Domain.Entities;
using EventFlow.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace EventFlow.Infrastructure.Persistence.Repositories;

public sealed class EndpointRepository(
    EventFlowDbContext dbContext) : IEndpointRepository
{
    public Task<Endpoint?> GetByIdAsync(
        TenantId tenantId,
        EndpointId endpointId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Endpoints
            .SingleOrDefaultAsync(
                endpoint =>
                    endpoint.Id == endpointId &&
                    endpoint.TenantId == tenantId,
                cancellationToken);
    }

    public async Task AddAsync(
        Endpoint endpoint,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(endpoint);

        await dbContext.Endpoints.AddAsync(
            endpoint,
            cancellationToken);
    }
}