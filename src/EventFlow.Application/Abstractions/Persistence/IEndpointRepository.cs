using EventFlow.Domain.Entities;
using EventFlow.Domain.ValueObjects;

namespace EventFlow.Application.Abstractions.Persistence;

public interface IEndpointRepository
{
    Task<Endpoint?> GetByIdAsync(
        TenantId tenantId,
        EndpointId endpointId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Endpoint>> ListAsync(
        TenantId tenantId,
        CancellationToken cancellationToken = default,
        int offset = 0, int? limit = null);

    Task AddAsync(
        Endpoint endpoint,
        CancellationToken cancellationToken = default);
}
