using EventFlow.Application.Abstractions.Persistence;
using EventFlow.Domain.Entities;
using EventFlow.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace EventFlow.Infrastructure.Persistence.Repositories;

public sealed class EventRepository(
    EventFlowDbContext dbContext) : IEventRepository
{
    public Task<Event?> GetByIdAsync(
        TenantId tenantId,
        EventId eventId,
        CancellationToken cancellationToken = default)
    {
        return dbContext.Events
            .SingleOrDefaultAsync(
                @event =>
                    @event.Id == eventId &&
                    @event.TenantId == tenantId,
                cancellationToken);
    }

    public async Task AddAsync(
        Event @event,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(@event);

        await dbContext.Events.AddAsync(
            @event,
            cancellationToken);
    }
}