using System.Text.Json;
using EventFlow.Application.Abstractions;
using EventFlow.Application.Features.Deliveries.Commands.ProcessDelivery;
using EventFlow.Domain.ValueObjects;
using EventFlow.Infrastructure.Persistence;
using EventFlow.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using RabbitMQ.Client;
using RabbitMQ.Client.Exceptions;

namespace EventFlow.Worker;

internal sealed class Worker(
    ConnectionFactory broker,
    IServiceScopeFactory scopes,
    TimeProvider clock,
    DeliveryServices.DeliveryTiming timing,
    IReadOnlyDictionary<(Guid TenantId, Guid EndpointId), WebhookReceiver> receivers,
    WorkerMetrics metrics,
    ILogger<Worker> logger) : BackgroundService
{
    private const string QueueName = "eventflow.deliveries";
    private const int BatchSize = 16;
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(1);
    private readonly EndpointId[] configuredEndpoints =
        receivers.Keys.Select(key => EndpointId.From(key.EndpointId)).ToArray();

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
        var messaging = RunBrokerAsync(lifetime.Token);
        var recovery = RunRecoveryAsync(lifetime.Token);
        await Task.WhenAny(messaging, recovery);
        await lifetime.CancelAsync();
        await Task.WhenAll(messaging, recovery);
    }

    private async Task RunBrokerAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var connection = await broker.CreateConnectionAsync(stoppingToken);
                var confirms = new CreateChannelOptions(
                    publisherConfirmationsEnabled: true, publisherConfirmationTrackingEnabled: true);
                await using var publisher = await connection.CreateChannelAsync(confirms, stoppingToken);
                await using var consumer = await connection.CreateChannelAsync(cancellationToken: stoppingToken);
                await publisher.QueueDeclareAsync(
                    QueueName, durable: true, exclusive: false, autoDelete: false, cancellationToken: stoppingToken);

                while (!stoppingToken.IsCancellationRequested)
                {
                    var published = await PublishBatchAsync(publisher, stoppingToken);
                    var consumed = await ProcessBatchAsync(consumer, stoppingToken);
                    if (published < BatchSize && consumed < BatchSize)
                        await Task.Delay(PollInterval, stoppingToken);
                }
            }
            catch (Exception exception) when (IsRecoverable(exception) && !stoppingToken.IsCancellationRequested)
            {
                metrics.RecordRecoverableError("broker");
                logger.LogWarning("Delivery broker loop will reconnect after {ErrorType}.", exception.GetType().Name);
                await Task.Delay(PollInterval, stoppingToken);
            }
        }
    }

    private async Task<int> PublishBatchAsync(IChannel publisher, CancellationToken token)
    {
        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<EventFlowDbContext>();
        var messages = await db.DeliveryOutbox.AsNoTracking()
            .Where(m => m.PublishedAt == null)
            .OrderBy(m => m.CreatedAt)
            .ThenBy(m => m.DeliveryId)
            .Take(BatchSize)
            .ToListAsync(token);

        foreach (var message in messages)
        {
            var command = new ProcessDeliveryCommand(message.TenantId.Value, message.DeliveryId.Value);
            var properties = new BasicProperties
            {
                ContentType = "application/json",
                MessageId = command.DeliveryId.ToString("D"),
                Persistent = true
            };
            // Confirmation does not make the PostgreSQL update atomic with RabbitMQ.
            // Consumers must tolerate duplicates if this process stops between the two.
            using var confirmDeadline = CancellationTokenSource.CreateLinkedTokenSource(token);
            confirmDeadline.CancelAfter(broker.ContinuationTimeout);
            await publisher.BasicPublishAsync(
                exchange: "", routingKey: QueueName, mandatory: true, properties,
                JsonSerializer.SerializeToUtf8Bytes(command), cancellationToken: confirmDeadline.Token);

            var publishedAt = clock.GetUtcNow();
            var marked = await db.DeliveryOutbox
                .Where(m => m.DeliveryId == message.DeliveryId && m.PublishedAt == null)
                .ExecuteUpdateAsync(update => update.SetProperty(m => m.PublishedAt, publishedAt), token);
            if (marked != 0)
                metrics.RecordPublished();
        }

        return messages.Count;
    }

    private async Task<int> ProcessBatchAsync(IChannel consumer, CancellationToken token)
    {
        for (var index = 0; index < BatchSize; index++)
        {
            var message = await consumer.BasicGetAsync(QueueName, autoAck: false, cancellationToken: token);
            if (message is null)
                return index;

            var command = ReadCommand(message.Body);
            if (command is null)
            {
                logger.LogWarning("Rejected a malformed delivery message.");
                await consumer.BasicRejectAsync(message.DeliveryTag, requeue: false, cancellationToken: token);
                continue;
            }

            await using var scope = scopes.CreateAsyncScope();
            var handler = scope.ServiceProvider.GetRequiredService<ProcessDeliveryHandler>();
            var result = await handler.HandleAsync(command, token);
            if (!result.IsSuccess)
            {
                logger.LogWarning("Rejected a message referencing an unknown delivery {DeliveryId}.", command.DeliveryId);
                await consumer.BasicRejectAsync(message.DeliveryTag, requeue: false, cancellationToken: token);
                continue;
            }

            metrics.RecordProcessing(result.Value);
            await consumer.BasicAckAsync(message.DeliveryTag, multiple: false, cancellationToken: token);
            logger.LogDebug("Acknowledged delivery {DeliveryId}: {Outcome}", command.DeliveryId, result.Value);
        }

        return BatchSize;
    }

    private async Task RunRecoveryAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var store = scope.ServiceProvider.GetRequiredService<DeliveryProcessingStore>();
                var handler = scope.ServiceProvider.GetRequiredService<ProcessDeliveryHandler>();
                var now = clock.GetUtcNow();
                var approved = await FindApprovedEndpointsAsync(scope.ServiceProvider, token);
                var due = await store.FindRecoverableAsync(now, now - timing.Lease, approved, BatchSize, token);
                foreach (var command in due)
                {
                    var result = await handler.HandleAsync(command, token);
                    if (result.IsSuccess)
                        metrics.RecordProcessing(result.Value);
                }
            }
            catch (Exception exception) when (IsRecoverable(exception) && !token.IsCancellationRequested)
            {
                metrics.RecordRecoverableError("recovery");
                logger.LogWarning("Delivery recovery loop will retry after {ErrorType}.", exception.GetType().Name);
            }
            await Task.Delay(PollInterval, token);
        }
    }

    private async Task<EndpointId[]> FindApprovedEndpointsAsync(
        IServiceProvider services, CancellationToken token)
    {
        if (configuredEndpoints.Length == 0)
            return [];

        var db = services.GetRequiredService<EventFlowDbContext>();
        var sender = services.GetRequiredService<IWebhookSender>();
        var endpoints = await db.Endpoints.AsNoTracking()
            .Where(e => e.IsActive && !e.IsDeleted && configuredEndpoints.Contains(e.Id))
            .Select(e => new { e.Id, e.TenantId, e.Url })
            .ToListAsync(token);
        return endpoints.Where(e => sender.IsApproved(e.TenantId.Value, e.Id.Value, e.Url.Value))
            .Select(e => e.Id)
            .ToArray();
    }

    private static ProcessDeliveryCommand? ReadCommand(ReadOnlyMemory<byte> body)
    {
        if (body.Length > 512)
            return null;

        try
        {
            var command = JsonSerializer.Deserialize<ProcessDeliveryCommand>(body.Span);
            return command is not null && command.TenantId != Guid.Empty && command.DeliveryId != Guid.Empty
                ? command : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static bool IsRecoverable(Exception exception) =>
        exception is RabbitMQClientException or NpgsqlException or DbUpdateException or IOException
            or TimeoutException or OperationCanceledException
            or InvalidOperationException { InnerException: NpgsqlException { IsTransient: true } };
}
