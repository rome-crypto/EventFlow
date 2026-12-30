using EventFlow.Domain.Entities;
using EventFlow.Domain.ValueObjects;

namespace EventFlow.Application.Abstractions.Persistence;

public interface IDeliveryProcessingStore
{
    Task<IReadOnlyList<DeliveryId>> FindDueAsync(
        TenantId tenantId, DateTimeOffset now, DateTimeOffset expiredBeforeOrAt,
        int limit, CancellationToken cancellationToken);

    // Load fresh state under an exclusive lock and commit before returning.
    Task<T> WithLockAsync<T>(
        TenantId tenantId,
        DeliveryId deliveryId,
        Func<Delivery?, IEventRepository, IEndpointRepository, CancellationToken, Task<T>> operation,
        CancellationToken cancellationToken);
}
