using EventFlow.Application.Abstractions;
using EventFlow.Application.Common;
using EventFlow.Application.Features.Deliveries.Commands.ProcessDelivery;
using EventFlow.Domain.Entities;
using EventFlow.Domain.Enums;
using EventFlow.Domain.ValueObjects;
using EventFlow.Infrastructure.Persistence;
using EventFlow.Infrastructure.Persistence.Repositories;
using EventFlow.Infrastructure.Tests.Integration.Fixtures;
using Microsoft.EntityFrameworkCore;

namespace EventFlow.Infrastructure.Tests.Integration.Persistence;

[Collection(PostgreSqlCollection.Name)]
public sealed class DeliveryProcessingTests(PostgreSqlFixture database)
{
    private readonly Clock _clock = new();
    private readonly Sender _sender = new();
    private static readonly TimeSpan Lease = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Delay = TimeSpan.FromSeconds(5);

    [Fact]
    public async Task ConcurrentDuplicate_SeesCommittedAttemptWithoutWaitingForHttp()
    {
        var command = await SeedAsync();
        var response = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        _sender.Send = () => response.Task;
        var first = Handler().HandleAsync(command);
        try
        {
            await WaitForSendAsync(first);
            Assert.Equal(DeliveryStatus.InProgress, (await ReadAsync(command)).Status);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
            var duplicate = await Handler().HandleAsync(command, timeout.Token);
            Assert.Equal(ProcessingOutcome.Busy, duplicate.Value);
        }
        finally
        {
            response.TrySetResult(204);
        }

        Assert.Equal(ProcessingOutcome.Succeeded, (await first).Value);
        await ExpectAsync(command, ProcessingOutcome.AlreadyCompleted);
        var sent = Assert.Single(_sender.Requests);
        Assert.Equal(command.DeliveryId, sent.DeliveryId);
        Assert.Equal(204, Assert.Single((await ReadAsync(command)).Attempts).HttpStatusCode);
    }

    [Fact]
    public async Task ExpiredLease_RecoversAndDiscardsOldResultDuringNewAttempt()
    {
        var command = await SeedAsync();
        var late = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        _sender.Send = () => late.Task;
        var first = Handler().HandleAsync(command);
        await WaitForSendAsync(first);
        Assert.Empty(await Handler().FindDueAsync(command.TenantId, 10));
        _clock.Now += Lease;
        Assert.Empty(await Handler().FindDueAsync(Guid.NewGuid(), 10));
        Assert.Equal(command, Assert.Single(await Handler().FindDueAsync(command.TenantId, 10)));
        await ExpectAsync(command, ProcessingOutcome.RetryScheduled);
        var recovered = await ReadAsync(command);
        Assert.Equal(DeliveryAttemptStatus.TimedOut, Assert.Single(recovered.Attempts).Status);
        Assert.Equal(_clock.Now + Delay, recovered.NextAttemptAt);
        await ExpectAsync(command, ProcessingOutcome.NotDue);
        Assert.Empty(await Handler().FindDueAsync(command.TenantId, 10));
        Assert.Single(_sender.Requests);

        _clock.Now += Delay;
        Assert.Equal(command, Assert.Single(await Handler().FindDueAsync(command.TenantId, 10)));
        var retry = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        _sender.Started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _sender.Send = () => retry.Task;
        var second = Handler().HandleAsync(command);
        await WaitForSendAsync(second);
        late.SetResult(200);
        Assert.Equal(ProcessingOutcome.Superseded, (await first).Value);
        retry.SetResult(201);
        Assert.Equal(ProcessingOutcome.Succeeded, (await second).Value);
        Assert.Equal(2, _sender.Requests.Count);
        Assert.Equal(_sender.Requests[0].DeliveryId, _sender.Requests[1].DeliveryId);
        Assert.NotEqual(_sender.Requests[0].AttemptId, _sender.Requests[1].AttemptId);
        var saved = await ReadAsync(command);
        Assert.Equal(2, saved.AttemptCount);
        Assert.Equal(201, saved.Attempts.Single(a => a.AttemptNumber == 2).HttpStatusCode);
        Assert.Empty(await Handler().FindDueAsync(command.TenantId, 10));
    }

    [Fact]
    public async Task ShutdownCancellation_LeavesReservationForRecoveryInsteadOfRecordingHttpTimeout()
    {
        var command = await SeedAsync();
        using var shutdown = new CancellationTokenSource();
        _sender.Send = () =>
        {
            shutdown.Cancel();
            return Task.FromCanceled<int>(shutdown.Token);
        };
        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Handler().HandleAsync(command, shutdown.Token));
        Assert.Equal(DeliveryStatus.InProgress, (await ReadAsync(command)).Status);
        _clock.Now += Lease;
        await ExpectAsync(command, ProcessingOutcome.RetryScheduled);
        _clock.Now += Delay;
        _sender.Send = () => throw new TaskCanceledException();
        await ExpectAsync(command, ProcessingOutcome.DeadLetter);
        Assert.All((await ReadAsync(command)).Attempts,
            attempt => Assert.Equal(DeliveryAttemptStatus.TimedOut, attempt.Status));
    }

    [Fact]
    public async Task FailedResponseAndTransportFailure_ExhaustBudgetWithoutLeakingException()
    {
        var command = await SeedAsync();
        _sender.Send = () => Task.FromResult(503);
        await ExpectAsync(command, ProcessingOutcome.RetryScheduled);
        _clock.Now += Delay - TimeSpan.FromMilliseconds(1);
        await ExpectAsync(command, ProcessingOutcome.NotDue);
        _clock.Now += TimeSpan.FromMilliseconds(1);
        _sender.Send = () => throw new HttpRequestException("private transport details");
        await ExpectAsync(command, ProcessingOutcome.DeadLetter);
        await ExpectAsync(command, ProcessingOutcome.AlreadyCompleted);
        var saved = await ReadAsync(command);
        Assert.Equal(2, saved.AttemptCount);
        Assert.Equal(503, saved.Attempts.Single(a => a.AttemptNumber == 1).HttpStatusCode);
        Assert.DoesNotContain("private", saved.LastError!);
        Assert.Null(saved.NextAttemptAt);
    }

    [Fact]
    public async Task ForeignTenantAndDisabledEndpoint_DoNotStartAttempt()
    {
        var command = await SeedAsync();
        var foreign = await Handler().HandleAsync(command with { TenantId = Guid.NewGuid() });
        Assert.Equal(ErrorCodes.DeliveryNotFound, foreign.Error?.Code);
        await using var db = database.CreateContext();
        var tenant = TenantId.From(command.TenantId);
        var endpoint = await db.Endpoints.SingleAsync(e => e.TenantId == tenant);
        endpoint.Deactivate();
        await db.SaveChangesAsync();
        await ExpectAsync(command, ProcessingOutcome.EndpointUnavailable);
        Assert.Empty(_sender.Requests);
        Assert.Empty((await ReadAsync(command)).Attempts);
    }

    [Fact]
    public async Task UnapprovedReceiverDoesNotSpendAnAttempt()
    {
        var command = await SeedAsync();
        _sender.Approved = false;
        _sender.Send = () => Task.FromResult(204);

        await ExpectAsync(command, ProcessingOutcome.ReceiverNotApproved);

        var delivery = await ReadAsync(command);
        Assert.Equal(DeliveryStatus.Pending, delivery.Status);
        Assert.Empty(delivery.Attempts);
        Assert.Empty(_sender.Requests);
    }

    private ProcessDeliveryHandler Handler() => new(
        new DeliveryProcessingStore(new DbContextOptionsBuilder<EventFlowDbContext>()
            .UseNpgsql(database.ConnectionString).Options),
        _sender, _clock, RetryPolicy.Create(2, Delay, Delay, 1), Lease);

    private async Task ExpectAsync(ProcessDeliveryCommand command, ProcessingOutcome outcome)
    {
        var result = await Handler().HandleAsync(command);
        Assert.True(result.IsSuccess);
        Assert.Equal(outcome, result.Value);
    }

    private async Task WaitForSendAsync(Task processing)
    {
        var started = _sender.Started.Task;
        await Task.WhenAny(started, processing).WaitAsync(TimeSpan.FromSeconds(10));
        if (!started.IsCompleted)
            await processing;
        Assert.True(started.IsCompleted);
    }

    private async Task<ProcessDeliveryCommand> SeedAsync()
    {
        await using var db = database.CreateContext();
        var now = _clock.Now;
        var tenant = Tenant.Create("processing", now);
        var endpoint = Endpoint.Create(tenant.Id, WebhookUrl.Create("https://example.com/hook"), now);
        var message = Event.Create(tenant.Id, EventType.Create("order.created"),
            DeliveryPayload.Create("""{"id":42}"""), now, now);
        var delivery = Delivery.Create(tenant.Id, message.Id, endpoint.Id, now);
        db.AddRange(tenant, endpoint, message, delivery);
        await db.SaveChangesAsync();
        return new(tenant.Id.Value, delivery.Id.Value);
    }

    private async Task<Delivery> ReadAsync(ProcessDeliveryCommand command)
    {
        await using var db = database.CreateContext();
        return (await new DeliveryRepository(db).GetByIdAsync(
            TenantId.From(command.TenantId), DeliveryId.From(command.DeliveryId)))!;
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UnixEpoch.AddYears(56);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Sender : IWebhookSender
    {
        public bool Approved { get; set; } = true;
        public bool IsApproved(Guid tenantId, Guid endpointId, string url) => Approved;
        public List<WebhookRequest> Requests { get; } = [];
        public TaskCompletionSource Started { get; set; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Func<Task<int>> Send { get; set; } = () => throw new InvalidOperationException();

        public async Task<WebhookResponse> SendAsync(WebhookRequest request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            Started.TrySetResult();
            return new WebhookResponse(await Send());
        }
    }
}
