using System.Collections.Concurrent;
using System.Data.Common;
using System.Diagnostics.Metrics;
using System.Text.Json;
using EventFlow.Application.Abstractions;
using EventFlow.Application.Common;
using EventFlow.Application.Features.Deliveries.Commands.ProcessDelivery;
using EventFlow.Application.Features.Deliveries.Commands.ReplayDelivery;
using EventFlow.Application.Features.Events.Commands.PublishEvent;
using EventFlow.Domain.Entities;
using EventFlow.Domain.Enums;
using EventFlow.Domain.ValueObjects;
using EventFlow.Infrastructure.Persistence;
using EventFlow.Infrastructure.Persistence.Repositories;
using EventFlow.Infrastructure.Tests.Integration.Fixtures;
using EventFlow.Worker;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Npgsql;
using RabbitMQ.Client;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;

namespace EventFlow.Infrastructure.Tests.Integration;

public sealed class DeliveryWorkerTests(PostgreSqlFixture database)
    : IClassFixture<PostgreSqlFixture>
{
    [Theory]
    [InlineData(204, DeliveryStatus.Succeeded, true)]
    [InlineData(503, DeliveryStatus.DeadLetter, false)]
    public async Task ConfirmedMessagesRetryAndReachTheExpectedTerminalState(
        int secondResponse, DeliveryStatus expectedStatus, bool injectDatabaseFailure)
    {
        var measurements = new ConcurrentQueue<(string Name, long Value, string? Outcome)>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, active) =>
        {
            if (instrument.Meter.Name == "EventFlow.Worker")
                active.EnableMeasurementEvents(instrument);
        };
        listener.SetMeasurementEventCallback<long>((instrument, value, tags, _) =>
        {
            string? outcome = null;
            foreach (var tag in tags)
            {
                if (tag.Key == "outcome")
                    outcome = tag.Value as string;
            }
            measurements.Enqueue((instrument.Name, value, outcome));
        });
        listener.Start();

        await using var broker = CreateBroker();
        await broker.StartAsync();

        var (tenantId, deliveryId, endpointId) = await PublishAsync();
        var uri = BrokerUri(broker);
        var builder = ConfigureWorker(uri, tenantId, endpointId);
        if (injectDatabaseFailure)
        {
            var failure = new ConnectionFailure();
            builder.Services.AddDbContext<EventFlowDbContext>(options => options.AddInterceptors(failure));
        }
        var receiver = new RecordingReceiver(tenantId, endpointId, secondResponse);
        builder.Services.AddSingleton<IWebhookSender>(receiver);
        var logs = new WorkerLogs();
        builder.Logging.AddProvider(logs).AddFilter("EventFlow.Worker", LogLevel.Debug);
        using var worker = builder.Build();
        await worker.StartAsync();
        try
        {
            await WaitForAsync(async token =>
            {
                await using var verify = database.CreateContext();
                var delivery = await verify.Deliveries.SingleAsync(x => x.Id == deliveryId, token);
                return delivery.Status == expectedStatus;
            });
            if (injectDatabaseFailure)
            {
                Assert.Contains(logs.Messages, message =>
                    message.Contains("loop will ", StringComparison.Ordinal) &&
                    message.EndsWith("after InvalidOperationException.", StringComparison.Ordinal));
            }

            var factory = new ConnectionFactory { Uri = new Uri(uri) };
            await using var connection = await factory.CreateConnectionAsync();
            await using var channel = await connection.CreateChannelAsync(new CreateChannelOptions(true, true));
            var duplicate = JsonSerializer.SerializeToUtf8Bytes(
                new ProcessDeliveryCommand(tenantId.Value, deliveryId.Value));
            await channel.BasicPublishAsync("", "eventflow.deliveries", mandatory: true,
                new BasicProperties { Persistent = true }, duplicate);
            await WaitForAsync(_ => Task.FromResult(logs.Messages.Contains(
                $"Acknowledged delivery {deliveryId.Value}: AlreadyCompleted")));

            Assert.Equal(1, measurements.Where(m => m.Name == "eventflow.outbox.published").Sum(m => m.Value));
            Assert.Contains(measurements, m => m.Name == "eventflow.delivery.processing" && m.Outcome == "RetryScheduled");
            Assert.Contains(measurements, m => m.Name == "eventflow.delivery.processing" && m.Outcome == expectedStatus.ToString());
            if (injectDatabaseFailure)
                Assert.Contains(measurements, m => m.Name == "eventflow.worker.errors");

            await using var verify = database.CreateContext();
            var message = await verify.DeliveryOutbox.SingleAsync(x => x.DeliveryId == deliveryId);
            Assert.NotNull(message.PublishedAt);
            var saved = await verify.Deliveries.Include(d => d.Attempts).SingleAsync(x => x.Id == deliveryId);
            Assert.Equal(new int?[] { 503, secondResponse },
                saved.Attempts.OrderBy(a => a.AttemptNumber).Select(a => a.HttpStatusCode));
            var requests = receiver.Requests.ToArray();
            Assert.Equal(2, requests.Length);
            Assert.All(requests, r => Assert.Equal(deliveryId.Value, r.DeliveryId));
            Assert.NotEqual(requests[0].AttemptId, requests[1].AttemptId);

            if (expectedStatus == DeliveryStatus.DeadLetter)
            {
                using var scope = worker.Services.CreateScope();
                var replay = scope.ServiceProvider.GetRequiredService<ReplayDeliveryHandler>();
                var command = new ReplayDeliveryCommand(tenantId.Value, deliveryId.Value, 2, "operator-test-key");
                Assert.True((await replay.HandleAsync(command)).IsSuccess);
                await WaitForAsync(async token =>
                {
                    await using var recheck = database.CreateContext();
                    var state = await recheck.Deliveries.SingleAsync(x => x.Id == deliveryId, token);
                    return state.AttemptCount == 4 && state.Status == DeliveryStatus.DeadLetter;
                });
                var attemptNumbers = await verify.DeliveryAttempts.Where(a => a.DeliveryId == deliveryId)
                    .OrderBy(a => a.AttemptNumber).Select(a => a.AttemptNumber).ToListAsync();
                Assert.Equal([1, 2, 3, 4], attemptNumbers);
                var allRequests = receiver.Requests.ToArray();
                Assert.Equal(4, allRequests.Length);
                Assert.All(allRequests, request => Assert.Equal(deliveryId.Value, request.DeliveryId));
                Assert.Equal(4, allRequests.Select(request => request.AttemptId).Distinct().Count());
                var stale = await replay.HandleAsync(command);
                Assert.Equal(ErrorCodes.ReplayConflict, stale.Error?.Code);
            }
        }
        finally
        {
            await worker.StopAsync();
        }
    }

    [Fact]
    public async Task BrokerOutageLeavesTheOutboxPendingUntilTheSameWorkerReconnects()
    {
        await using var broker = CreateBroker();
        await broker.StartAsync();
        await SetBrokerStateAsync(broker, "stop_app");

        var (tenant, delivery, endpoint) = await PublishAsync();
        var receiver = new RecordingReceiver(tenant, endpoint, 204, firstResponse: 204);
        var builder = ConfigureWorker(BrokerUri(broker), tenant, endpoint);
        builder.Services.AddSingleton<IWebhookSender>(receiver);
        var logs = new WorkerLogs();
        builder.Logging.AddProvider(logs);
        using var worker = builder.Build();
        await worker.StartAsync();
        try
        {
            await WaitForAsync(_ => Task.FromResult(logs.Messages.Any(
                message => message.StartsWith("Delivery broker loop will reconnect", StringComparison.Ordinal))));
            await using (var verify = database.CreateContext())
            {
                var outbox = await verify.DeliveryOutbox.SingleAsync(m => m.DeliveryId == delivery);
                var saved = await verify.Deliveries.SingleAsync(d => d.Id == delivery);
                Assert.Null(outbox.PublishedAt);
                Assert.Equal(DeliveryStatus.Pending, saved.Status);
                Assert.Empty(receiver.Requests);
            }

            await SetBrokerStateAsync(broker, "start_app");
            await WaitForAsync(async token =>
            {
                await using var verify = database.CreateContext();
                return await verify.Deliveries.AnyAsync(d => d.Id == delivery && d.Status == DeliveryStatus.Succeeded, token);
            });

            await using var restored = database.CreateContext();
            var message = await restored.DeliveryOutbox.SingleAsync(m => m.DeliveryId == delivery);
            Assert.NotNull(message.PublishedAt);
            Assert.Equal(delivery.Value, Assert.Single(receiver.Requests).DeliveryId);
        }
        finally
        {
            await worker.StopAsync();
        }
    }

    [Fact]
    public async Task RestartedWorkerRecoversAnInterruptedAttemptAndRetainsDeliveryIdentity()
    {
        await using var broker = CreateBroker();
        await broker.StartAsync();
        var (tenant, delivery, endpoint) = await PublishAsync();
        var clock = new TestClock();
        var receiver = new InterruptibleReceiver(tenant, endpoint);
        var firstBuilder = ConfigureWorker(BrokerUri(broker), tenant, endpoint);
        firstBuilder.Services.AddSingleton<TimeProvider>(clock);
        firstBuilder.Services.AddSingleton<IWebhookSender>(receiver);
        using (var first = firstBuilder.Build())
        {
            await first.StartAsync();
            try
            {
                var reserved = await receiver.FirstAttempt.Task.WaitAsync(TimeSpan.FromSeconds(15));
                Assert.Equal(delivery.Value, reserved.DeliveryId);
            }
            finally
            {
                await first.StopAsync();
            }
        }

        await using (var verify = database.CreateContext())
        {
            var saved = await verify.Deliveries.SingleAsync(d => d.Id == delivery);
            Assert.Equal(DeliveryStatus.InProgress, saved.Status);
        }

        clock.Advance(TimeSpan.FromSeconds(30));
        var secondBuilder = ConfigureWorker(BrokerUri(broker), tenant, endpoint);
        secondBuilder.Services.AddSingleton<TimeProvider>(clock);
        secondBuilder.Services.AddSingleton<IWebhookSender>(receiver);
        using var restarted = secondBuilder.Build();
        await restarted.StartAsync();
        try
        {
            await WaitForStatusAsync(DeliveryStatus.RetryScheduled);
            clock.Advance(TimeSpan.FromSeconds(1));
            await WaitForStatusAsync(DeliveryStatus.Succeeded);

            await using var verify = database.CreateContext();
            var attempts = await verify.DeliveryAttempts.Where(a => a.DeliveryId == delivery)
                .OrderBy(a => a.AttemptNumber).ToListAsync();
            Assert.Equal([DeliveryAttemptStatus.TimedOut, DeliveryAttemptStatus.Succeeded],
                attempts.Select(attempt => attempt.Status).ToArray());
            var retried = await receiver.SecondAttempt.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(delivery.Value, retried.DeliveryId);
            Assert.NotEqual((await receiver.FirstAttempt.Task).AttemptId, retried.AttemptId);
        }
        finally
        {
            await restarted.StopAsync();
        }

        Task WaitForStatusAsync(DeliveryStatus expected) => WaitForAsync(async token =>
        {
            await using var verify = database.CreateContext();
            var status = await verify.Deliveries.Where(d => d.Id == delivery).Select(d => d.Status).SingleAsync(token);
            return status == expected;
        });
    }

    private static IContainer CreateBroker() => new ContainerBuilder("rabbitmq:4.2-alpine")
        .WithEnvironment("RABBITMQ_DEFAULT_USER", "eventflow")
        .WithEnvironment("RABBITMQ_DEFAULT_PASS", "eventflow-test")
        .WithPortBinding(5672, true)
        .WithWaitStrategy(Wait.ForUnixContainer().UntilMessageIsLogged("Server startup complete"))
        .Build();

    private static string BrokerUri(IContainer broker) =>
        $"amqp://eventflow:eventflow-test@{broker.Hostname}:{broker.GetMappedPublicPort(5672)}";

    private static async Task SetBrokerStateAsync(IContainer broker, string command)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var result = await broker.ExecAsync(["rabbitmqctl", command], timeout.Token);
        Assert.True(result.ExitCode == 0, $"rabbitmqctl {command} exited {result.ExitCode}: {result.Stderr}");
    }

    private HostApplicationBuilder ConfigureWorker(string uri, TenantId tenant, EndpointId endpoint)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration["ConnectionStrings:EventFlow"] = database.ConnectionString;
        builder.Configuration["RabbitMq:Uri"] = uri;
        builder.Configuration["Webhook:InitialRetrySeconds"] = "1";
        builder.Configuration["Webhook:MaxAttempts"] = "2";
        builder.Configuration["Webhook:Receivers:Test:TenantId"] = tenant.Value.ToString();
        builder.Configuration["Webhook:Receivers:Test:EndpointId"] = endpoint.Value.ToString();
        builder.Configuration["Webhook:Receivers:Test:Url"] = "https://example.com/worker";
        builder.Configuration["Webhook:Receivers:Test:SigningKey"] = Convert.ToBase64String(new byte[32]);
        builder.Services.AddEventFlowDelivery(builder.Configuration);
        return builder;
    }

    private static async Task WaitForAsync(Func<CancellationToken, Task<bool>> condition)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        using var timer = new PeriodicTimer(TimeSpan.FromMilliseconds(100));
        try
        {
            do
            {
                if (await condition(timeout.Token))
                    return;
            } while (await timer.WaitForNextTickAsync(timeout.Token));
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested)
        {
            Assert.Fail("Worker did not reach the expected delivery or queue state.");
        }
    }

    private async Task<(TenantId TenantId, DeliveryId DeliveryId, EndpointId EndpointId)> PublishAsync()
    {
        await using var db = database.CreateContext();
        var tenant = Tenant.Create("worker-tenant", DateTimeOffset.UtcNow);
        var endpoint = Endpoint.Create(tenant.Id, WebhookUrl.Create("https://example.com/worker"), DateTimeOffset.UtcNow);
        db.AddRange(tenant, endpoint);
        await db.SaveChangesAsync();

        var handler = new PublishEventHandler(
            new TenantRepository(db), new EventRepository(db),
            new EndpointRepository(db), new DeliveryRepository(db),
            new DeliveryOutbox(db), new PublicationKeys(db), new UnitOfWork(db), TimeProvider.System);
        var result = await handler.HandleAsync(new PublishEventCommand(tenant.Id.Value, "order.created", "{}"));
        Assert.True(result.IsSuccess);
        var id = await db.Deliveries.Where(d => d.TenantId == tenant.Id).Select(d => d.Id).SingleAsync();
        return (tenant.Id, id, endpoint.Id);
    }

    private sealed class RecordingReceiver(
        TenantId tenant, EndpointId endpoint, int secondResponse, int firstResponse = 503) : IWebhookSender
    {
        private int attemptCount;
        public ConcurrentQueue<WebhookRequest> Requests { get; } = new();
        public bool IsApproved(Guid tenantId, Guid endpointId, string url) =>
            tenantId == tenant.Value && endpointId == endpoint.Value;

        public Task<WebhookResponse> SendAsync(WebhookRequest request, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Requests.Enqueue(request);
            return Task.FromResult(new WebhookResponse(Interlocked.Increment(ref attemptCount) == 1 ? firstResponse : secondResponse));
        }
    }

    private sealed class TestClock : TimeProvider
    {
        private long ticks = DateTimeOffset.UtcNow.UtcTicks;
        public override DateTimeOffset GetUtcNow() => new(Interlocked.Read(ref ticks), TimeSpan.Zero);
        public void Advance(TimeSpan amount) => Interlocked.Add(ref ticks, amount.Ticks);
    }

    private sealed class InterruptibleReceiver(TenantId tenant, EndpointId endpoint) : IWebhookSender
    {
        public TaskCompletionSource<WebhookRequest> FirstAttempt { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource<WebhookRequest> SecondAttempt { get; } =
            new(TaskCreationOptions.RunContinuationsAsynchronously);

        public bool IsApproved(Guid tenantId, Guid endpointId, string url) =>
            tenantId == tenant.Value && endpointId == endpoint.Value;

        public async Task<WebhookResponse> SendAsync(WebhookRequest request, CancellationToken cancellationToken)
        {
            if (FirstAttempt.TrySetResult(request))
                await Task.Delay(Timeout.InfiniteTimeSpan, cancellationToken);

            SecondAttempt.TrySetResult(request);
            return new WebhookResponse(204);
        }
    }

    private sealed class ConnectionFailure : DbCommandInterceptor
    {
        private int failed;

        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<DbDataReader> result,
            CancellationToken cancellationToken = default)
        {
            if (Interlocked.Exchange(ref failed, 1) == 0)
                throw new NpgsqlException("Database connection briefly interrupted.", new TimeoutException());

            return ValueTask.FromResult(result);
        }
    }

    private sealed class WorkerLogs : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<string> Messages { get; } = new();
        public ILogger CreateLogger(string categoryName) => this;
        public bool IsEnabled(LogLevel logLevel) => true;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public void Log<TState>(LogLevel logLevel, Microsoft.Extensions.Logging.EventId eventId, TState state,
            Exception? exception, Func<TState, Exception?, string> formatter) =>
            Messages.Enqueue(formatter(state, exception));
        public void Dispose() { }
    }
}
