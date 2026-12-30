using EventFlow.Domain.ValueObjects;

namespace EventFlow.Application.Abstractions.Persistence;

public interface IPublicationKeys
{
    Task LockAsync(TenantId tenantId, string key, CancellationToken cancellationToken);
    Task<PublicationKey?> FindAsync(TenantId tenantId, string key, CancellationToken cancellationToken);
    Task AddAsync(PublicationKey publication, CancellationToken cancellationToken);
}

public sealed class PublicationKey(TenantId tenantId, string key, EventId eventId, byte[] requestHash)
{
    public TenantId TenantId { get; } = tenantId;
    public string Key { get; } = key;
    public EventId EventId { get; } = eventId;
    public byte[] RequestHash { get; } = requestHash;
}
