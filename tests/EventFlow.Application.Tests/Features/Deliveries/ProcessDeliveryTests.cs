using EventFlow.Application.Abstractions;
using EventFlow.Application.Abstractions.Persistence;
using EventFlow.Application.Common;
using EventFlow.Application.Features.Deliveries.Commands.ProcessDelivery;
using EventFlow.Domain.Entities;
using EventFlow.Domain.Enums;
using EventFlow.Domain.ValueObjects;

namespace EventFlow.Application.Tests.Features.Deliveries;

public sealed class ProcessDeliveryTests
{
    [Fact]
    public async Task InvalidCommandDoesNotReserveOrSend()
    {
        var fixture = new Fixture();
        var result = await fixture.Handler.HandleAsync(new(Guid.Empty, fixture.Delivery.Id.Value));
        Assert.Equal(ErrorCodes.Validation, result.Error?.Code);
        Assert.Equal(0, fixture.LockCount);
        Assert.Empty(fixture.Sent);
    }

    [Fact]
    public async Task SendRunsOutsideLockAndRetriesOnlyWhenDue()
    {
        var fixture = new Fixture();
        using var source = new CancellationTokenSource();
        fixture.Token = source.Token;
        var command = new ProcessDeliveryCommand(fixture.Delivery.TenantId.Value, fixture.Delivery.Id.Value);
        var first = await fixture.Handler.HandleAsync(command, source.Token);
        Assert.Equal(ProcessingOutcome.RetryScheduled, first.Value);
        Assert.Equal(fixture.Now.AddSeconds(3), fixture.Delivery.NextAttemptAt);
        var request = Assert.Single(fixture.Sent);
        Assert.Equal(command.DeliveryId, request.DeliveryId);
        Assert.Equal(fixture.Message.Payload.Json, request.Payload);
        Assert.Equal(fixture.Endpoint.Url.Value, request.Url);

        fixture.Now = fixture.Now.AddSeconds(3).AddTicks(-1);
        var early = await fixture.Handler.HandleAsync(command, source.Token);
        Assert.Equal(ProcessingOutcome.NotDue, early.Value);
        Assert.Single(fixture.Sent);
        fixture.Now = fixture.Now.AddTicks(1);
        var second = await fixture.Handler.HandleAsync(command, source.Token);
        Assert.True(second.IsSuccess);
        Assert.Equal(ProcessingOutcome.Succeeded, second.Value);
        Assert.Equal(2, fixture.Sent.Count);
        Assert.NotEqual(request.AttemptId, fixture.Sent[1].AttemptId);
        Assert.Null(fixture.Delivery.NextAttemptAt);
    }

    [Theory]
    [InlineData(429, 12, 12)]
    [InlineData(503, 7200, 60)]
    [InlineData(429, 1, 3)]
    [InlineData(503, -1, 3)]
    [InlineData(302, 30, 3)]
    public async Task RetryAfterCanOnlyRaiseTheDelayWithinPolicy(int status, int retryAfter, int expected)
    {
        var fixture = new Fixture { FirstResponse = new(status, TimeSpan.FromSeconds(retryAfter)) };
        var command = new ProcessDeliveryCommand(fixture.Delivery.TenantId.Value, fixture.Delivery.Id.Value);
        var result = await fixture.Handler.HandleAsync(command);

        Assert.Equal(ProcessingOutcome.RetryScheduled, result.Value);
        Assert.Equal(fixture.Now.AddSeconds(expected), fixture.Delivery.NextAttemptAt);
    }

    private sealed class Fixture : TimeProvider, IDeliveryProcessingStore, IWebhookSender,
        IEventRepository, IEndpointRepository
    {
        private bool _locked;
        public int LockCount { get; private set; }
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UnixEpoch;
        public CancellationToken Token { get; set; }
        public Event Message { get; }
        public Endpoint Endpoint { get; }
        public Delivery Delivery { get; }
        public List<WebhookRequest> Sent { get; } = [];
        public ProcessDeliveryHandler Handler { get; }
        public WebhookResponse FirstResponse { get; init; } = new(503);

        public Fixture()
        {
            var tenant = TenantId.New();
            Message = Event.Create(tenant, EventType.Create("order.created"),
                DeliveryPayload.Create("""{"id":42}"""), Now, Now);
            Endpoint = Endpoint.Create(tenant, WebhookUrl.Create("https://example.com/hook"), Now);
            Delivery = Delivery.Create(tenant, Message.Id, Endpoint.Id, Now);
            Handler = new(this, this, this,
                RetryPolicy.Create(2, TimeSpan.FromSeconds(3), TimeSpan.FromMinutes(1), 2),
                TimeSpan.FromMinutes(1));
        }

        public override DateTimeOffset GetUtcNow() => Now;

        public async Task<T> WithLockAsync<T>(TenantId tenantId, DeliveryId deliveryId,
            Func<Delivery?, IEventRepository, IEndpointRepository, CancellationToken, Task<T>> operation,
            CancellationToken cancellationToken)
        {
            Assert.Equal(Token, cancellationToken);
            Assert.Equal(Delivery.TenantId, tenantId);
            Assert.Equal(Delivery.Id, deliveryId);
            LockCount++;
            _locked = true;
            try { return await operation(Delivery, this, this, cancellationToken); }
            finally { _locked = false; }
        }

        public bool IsApproved(Guid tenantId, Guid endpointId, string url) => true;

        public Task<WebhookResponse> SendAsync(WebhookRequest request, CancellationToken cancellationToken)
        {
            Assert.Equal(Token, cancellationToken);
            Assert.False(_locked);
            Assert.Equal(DeliveryStatus.InProgress, Delivery.Status);
            Sent.Add(request);
            return Task.FromResult(Sent.Count == 1 ? FirstResponse : new WebhookResponse(204));
        }

        public Task<Event?> GetByIdAsync(TenantId tenantId, EventId eventId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(tenantId == Message.TenantId && eventId == Message.Id ? Message : null);

        public Task<Endpoint?> GetByIdAsync(TenantId tenantId, EndpointId endpointId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(tenantId == Endpoint.TenantId && endpointId == Endpoint.Id ? Endpoint : null);

        public Task<IReadOnlyList<DeliveryId>> FindDueAsync(TenantId tenantId, DateTimeOffset now,
            DateTimeOffset expiredBeforeOrAt, int limit, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
        public Task AddAsync(Event message, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task AddAsync(Endpoint endpoint, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
        public Task<IReadOnlyList<Endpoint>> ListAsync(TenantId tenantId,
            CancellationToken cancellationToken = default, int offset = 0, int? limit = null) =>
            throw new NotSupportedException();
    }
}
