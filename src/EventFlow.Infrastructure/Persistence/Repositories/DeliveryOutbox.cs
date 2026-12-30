using EventFlow.Application.Abstractions.Persistence;

namespace EventFlow.Infrastructure.Persistence.Repositories;

public sealed class DeliveryOutbox(EventFlowDbContext dbContext) : IDeliveryOutbox
{
    public async Task AddAsync(DeliveryOutboxMessage message, CancellationToken cancellationToken)
    {
        await dbContext.DeliveryOutbox.AddAsync(message, cancellationToken);
    }
}
