using EventFlow.Application.Abstractions.Persistence;
using EventFlow.Application.Common;
using EventFlow.Application.Features.Deliveries.Queries.GetDelivery;
using EventFlow.Application.Features.Deliveries.Queries.GetDeliveryAttempts;
using EventFlow.Application.Features.Deliveries.Queries.ListDeliveries;
using EventFlow.Domain.Entities;
using EventFlow.Domain.ValueObjects;
using Xunit;

namespace EventFlow.Application.Tests.Features.Deliveries;

public sealed class DeliveryQueryTests
{
    private readonly Store _store = new();

    [Fact]
    public async Task ListDeliveries_RejectsInvalidTenantOrPageBeforeReading()
    {
        var handler = new ListDeliveriesHandler(_store);
        var tenant = _store.Delivery.TenantId.Value;
        ListDeliveriesQuery[] invalid =
        [
            new(Guid.Empty), new(tenant, -1), new(tenant, 0, 0), new(tenant, 0, 101)
        ];
        foreach (var query in invalid)
            Assert.Equal(ErrorCodes.Validation, (await handler.HandleAsync(query)).Error?.Code);
    }

    [Fact]
    public async Task OwnerCanReadDeliveryAndAttemptHistory()
    {
        var delivery = _store.Delivery;
        var owner = delivery.TenantId.Value;
        var id = delivery.Id.Value;
        var history = new GetDeliveryAttemptsHandler(_store, _store);
        Assert.Empty((await history.HandleAsync(new(owner, id))).Value!);

        var attempt = delivery.StartAttempt(delivery.CreatedAt.AddSeconds(1));
        delivery.MarkAttemptSucceeded(attempt.Id, delivery.CreatedAt.AddSeconds(2), 200);

        var result = await new GetDeliveryHandler(_store, _store).HandleAsync(new(owner, id));
        Assert.Equal(id, result.Value!.Id);
        Assert.Equal("Succeeded", result.Value.Status);
        Assert.Equal(1, result.Value.AttemptCount);
        var item = Assert.Single((await history.HandleAsync(new(owner, id))).Value!);
        Assert.Equal(attempt.Id.Value, item.Id);
        Assert.Equal(200, item.HttpStatusCode);
    }

    [Fact]
    public async Task BothQueriesRejectInvalidOrInaccessibleResources()
    {
        var owner = _store.Delivery.TenantId.Value;
        var id = _store.Delivery.Id.Value;
        await Check(Guid.Empty, id, ErrorCodes.Validation);
        await Check(owner, Guid.Empty, ErrorCodes.Validation);
        await Check(Guid.NewGuid(), id, ErrorCodes.TenantNotFound);
        await Check(owner, Guid.NewGuid(), ErrorCodes.DeliveryNotFound);
        await Check(_store.Other.Id.Value, id, ErrorCodes.DeliveryNotFound);

        async Task Check(Guid tenant, Guid delivery, string code)
        {
            var detail = await new GetDeliveryHandler(_store, _store)
                .HandleAsync(new(tenant, delivery));
            var history = await new GetDeliveryAttemptsHandler(_store, _store)
                .HandleAsync(new(tenant, delivery));
            Assert.Equal(code, detail.Error?.Code);
            Assert.Equal(code, history.Error?.Code);
            Assert.Null(detail.Value);
            Assert.Null(history.Value);
        }
    }

    private sealed class Store : ITenantRepository, IDeliveryRepository
    {
        private readonly Tenant _owner = Tenant.Create("owner", DateTimeOffset.UtcNow);
        public Tenant Other { get; } = Tenant.Create("other", DateTimeOffset.UtcNow);
        public Delivery Delivery { get; }

        public Store()
        {
            Delivery = Delivery.Create(_owner.Id, EventId.New(), EndpointId.New(), DateTimeOffset.UtcNow);
        }

        public Task<Tenant?> GetByIdAsync(TenantId id, CancellationToken cancellationToken = default) =>
            Task.FromResult(id == _owner.Id ? _owner : id == Other.Id ? Other : null);

        public Task<Delivery?> GetByIdAsync(
            TenantId tenantId, DeliveryId deliveryId, CancellationToken cancellationToken = default) =>
            Task.FromResult(tenantId == Delivery.TenantId && deliveryId == Delivery.Id ? Delivery : null);

        public Task AddAsync(Tenant tenant, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<IReadOnlyList<Delivery>> ListAsync(
            TenantId tenantId, int offset, int limit, CancellationToken cancellationToken = default,
            EventId? eventId = null, EventFlow.Domain.Enums.DeliveryStatus? status = null) =>
            throw new NotSupportedException();

        public Task AddAsync(Delivery delivery, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();
    }
}
