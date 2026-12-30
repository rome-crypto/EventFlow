namespace EventFlow.Application.Abstractions.Persistence;

public interface IDeliveryOutbox
{
    Task AddAsync(DeliveryOutboxMessage message, CancellationToken cancellationToken);
}
