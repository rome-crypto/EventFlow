using EventFlow.Domain.Entities;
using EventFlow.Domain.ValueObjects;

namespace EventFlow.Application.Abstractions.Persistence;

public interface IEventRepository
{
    Task<Event?> GetByIdAsync(
        TenantId tenantId,
        EventId eventId,
        CancellationToken cancellationToken = default);

    Task AddAsync(
        Event @event,
        CancellationToken cancellationToken = default);
}