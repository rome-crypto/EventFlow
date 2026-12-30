using EventFlow.Application.Abstractions.Persistence;
using EventFlow.Application.Common;
using EventFlow.Application.Features.Events.Commands.PublishEvent;
using EventFlow.Application.Features.Events.Queries.GetEvent;
using EventFlow.Domain.Entities;
using EventFlow.Domain.ValueObjects;

namespace EventFlow.Application.Tests.Features.Events;

public sealed class EventUseCaseTests
{
    private static readonly DateTimeOffset Now =
        new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task PublishEvent_WithActiveEndpoints_CreatesEventAndDeliveries()
    {
        var tenant = CreateTenant();
        var activeEndpoint1 = CreateEndpoint(tenant.Id);
        var activeEndpoint2 = CreateEndpoint(tenant.Id);
        var inactiveEndpoint = CreateEndpoint(tenant.Id);
        inactiveEndpoint.Deactivate();

        var fixture = CreateFixture(
            tenant,
            activeEndpoint1,
            activeEndpoint2,
            inactiveEndpoint);

        var result = await fixture.PublishHandler.HandleAsync(
            new PublishEventCommand(
                tenant.Id.Value,
                "order.created",
                """{"orderId":123}"""));

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);

        Assert.Equal("order.created", result.Value.EventType);
        Assert.Equal("""{"orderId":123}""", result.Value.Payload);
        Assert.Equal(tenant.Id.Value, result.Value.TenantId);

        Assert.Single(fixture.EventRepository.Events);
        Assert.Equal(2, fixture.DeliveryRepository.Deliveries.Count);

        Assert.All(
            fixture.DeliveryRepository.Deliveries,
            delivery => Assert.Equal(
                result.Value.Id,
                delivery.EventId.Value));

        Assert.Equal(1, fixture.UnitOfWork.SaveChangesCount);
        Assert.Equal(1, fixture.UnitOfWork.TransactionCount);
    }

    [Fact]
    public async Task PublishEvent_WithDeletedEndpoint_DoesNotCreateDelivery()
    {
        var tenant = CreateTenant();

        var activeEndpoint = CreateEndpoint(tenant.Id);
        var deletedEndpoint = CreateEndpoint(tenant.Id);
        deletedEndpoint.Delete();

        var fixture = CreateFixture(
            tenant,
            activeEndpoint,
            deletedEndpoint);

        var result = await fixture.PublishHandler.HandleAsync(
            new PublishEventCommand(
                tenant.Id.Value,
                "order.created",
                """{"orderId":123}"""));

        Assert.True(result.IsSuccess);
        Assert.Single(fixture.EventRepository.Events);
        Assert.Single(fixture.DeliveryRepository.Deliveries);
    }

    [Fact]
    public async Task PublishEvent_WithoutActiveEndpoints_CreatesEventWithoutDeliveries()
    {
        var tenant = CreateTenant();

        var inactiveEndpoint = CreateEndpoint(tenant.Id);
        inactiveEndpoint.Deactivate();

        var fixture = CreateFixture(
            tenant,
            inactiveEndpoint);

        var result = await fixture.PublishHandler.HandleAsync(
            new PublishEventCommand(
                tenant.Id.Value,
                "order.created",
                """{"orderId":123}"""));

        Assert.True(result.IsSuccess);
        Assert.Single(fixture.EventRepository.Events);
        Assert.Empty(fixture.DeliveryRepository.Deliveries);
        Assert.Equal(1, fixture.UnitOfWork.SaveChangesCount);
    }

    [Fact]
    public async Task PublishEvent_WithEmptyTenantId_ReturnsValidationError()
    {
        var fixture = CreateFixture();

        var result = await fixture.PublishHandler.HandleAsync(
            new PublishEventCommand(
                Guid.Empty,
                "order.created",
                """{"orderId":123}"""));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.Validation, result.Error!.Code);
        Assert.Empty(fixture.EventRepository.Events);
        Assert.Equal(0, fixture.UnitOfWork.SaveChangesCount);
    }

    [Fact]
    public async Task PublishEvent_WithInvalidEventType_ReturnsValidationError()
    {
        var tenant = CreateTenant();
        var fixture = CreateFixture(tenant);

        var result = await fixture.PublishHandler.HandleAsync(
            new PublishEventCommand(
                tenant.Id.Value,
                " ",
                """{"orderId":123}"""));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.Validation, result.Error!.Code);
        Assert.Empty(fixture.EventRepository.Events);
    }

    [Fact]
    public async Task PublishEvent_WithInvalidPayload_ReturnsValidationError()
    {
        var tenant = CreateTenant();
        var fixture = CreateFixture(tenant);

        var result = await fixture.PublishHandler.HandleAsync(
            new PublishEventCommand(
                tenant.Id.Value,
                "order.created",
                "not-json"));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.Validation, result.Error!.Code);
        Assert.Empty(fixture.EventRepository.Events);
    }

    [Fact]
    public async Task PublishEvent_WithUnknownTenant_ReturnsTenantNotFound()
    {
        var fixture = CreateFixture();

        var result = await fixture.PublishHandler.HandleAsync(
            new PublishEventCommand(
                Guid.NewGuid(),
                "order.created",
                """{"orderId":123}"""));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.TenantNotFound, result.Error!.Code);
        Assert.Empty(fixture.EventRepository.Events);
    }

    [Fact]
    public async Task GetEvent_WithExistingEvent_ReturnsEvent()
    {
        var tenant = CreateTenant();
        var fixture = CreateFixture(tenant);

        var publishResult = await fixture.PublishHandler.HandleAsync(
            new PublishEventCommand(
                tenant.Id.Value,
                "order.created",
                """{"orderId":123}"""));

        Assert.True(publishResult.IsSuccess);

        var result = await fixture.GetEventHandler.HandleAsync(
            new GetEventQuery(
                tenant.Id.Value,
                publishResult.Value!.Id));

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        Assert.Equal(publishResult.Value.Id, result.Value.Id);
        Assert.Equal("order.created", result.Value.EventType);
    }

    [Fact]
    public async Task GetEvent_WithUnknownEvent_ReturnsEventNotFound()
    {
        var tenant = CreateTenant();
        var fixture = CreateFixture(tenant);

        var result = await fixture.GetEventHandler.HandleAsync(
            new GetEventQuery(
                tenant.Id.Value,
                Guid.NewGuid()));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.EventNotFound, result.Error!.Code);
    }

    [Fact]
    public async Task GetEvent_WithAnotherTenantId_DoesNotExposeEvent()
    {
        var tenant = CreateTenant();
        var anotherTenant = CreateTenant();

        var fixture = CreateFixture(tenant, anotherTenant);

        var publishResult = await fixture.PublishHandler.HandleAsync(
            new PublishEventCommand(
                tenant.Id.Value,
                "order.created",
                """{"orderId":123}"""));

        Assert.True(publishResult.IsSuccess);

        var result = await fixture.GetEventHandler.HandleAsync(
            new GetEventQuery(
                anotherTenant.Id.Value,
                publishResult.Value!.Id));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.EventNotFound, result.Error!.Code);
    }

    private static Tenant CreateTenant(string name = "Test Tenant")
        => Tenant.Create(name, Now);

    private static Endpoint CreateEndpoint(TenantId tenantId)
    {
        var url = WebhookUrl.Create("https://example.com/webhook");
        return Endpoint.Create(tenantId, url, Now);
    }

    private static TestFixture CreateFixture(params Tenant[] tenants)
    {
        var tenantRepository = new FakeTenantRepository(tenants);
        var eventRepository = new FakeEventRepository();
        var endpointRepository = new FakeEndpointRepository();
        var deliveryRepository = new FakeDeliveryRepository();
        var unitOfWork = new FakeUnitOfWork();

        return new TestFixture(
            new PublishEventHandler(
                tenantRepository,
                eventRepository,
                endpointRepository,
                deliveryRepository,
                new FakeDeliveryOutbox(),
                new UnusedPublicationKeys(),
                unitOfWork,
                new FixedTimeProvider(Now)),
            new GetEventHandler(
                tenantRepository,
                eventRepository),
            eventRepository,
            deliveryRepository,
            endpointRepository,
            unitOfWork);
    }

    private static TestFixture CreateFixture(
        Tenant tenant,
        params Endpoint[] endpoints)
    {
        var fixture = CreateFixture([tenant]);
        fixture.EndpointRepository.AddRange(endpoints);
        return fixture;
    }

    private static TestFixture CreateFixture(
        Tenant tenant,
        Tenant anotherTenant)
        => CreateFixture([tenant, anotherTenant]);

    private sealed record TestFixture(
        PublishEventHandler PublishHandler,
        GetEventHandler GetEventHandler,
        FakeEventRepository EventRepository,
        FakeDeliveryRepository DeliveryRepository,
        FakeEndpointRepository EndpointRepository,
        FakeUnitOfWork UnitOfWork);

    private sealed class FixedTimeProvider(DateTimeOffset utcNow)
        : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private sealed class FakeDeliveryOutbox : IDeliveryOutbox
    {
        public Task AddAsync(DeliveryOutboxMessage message, CancellationToken cancellationToken)
        {
            cancellationToken.ThrowIfCancellationRequested();
            return Task.CompletedTask;
        }
    }

    private sealed class UnusedPublicationKeys : IPublicationKeys
    {
        public Task LockAsync(TenantId tenantId, string key, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task<PublicationKey?> FindAsync(TenantId tenantId, string key, CancellationToken cancellationToken) =>
            throw new NotSupportedException();

        public Task AddAsync(PublicationKey publication, CancellationToken cancellationToken) =>
            throw new NotSupportedException();
    }

    private sealed class FakeTenantRepository(
        IEnumerable<Tenant> tenants) : ITenantRepository
    {
        private readonly List<Tenant> _tenants = tenants.ToList();

        public Task<Tenant?> GetByIdAsync(
            TenantId tenantId,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult(
                _tenants.FirstOrDefault(x => x.Id == tenantId));
        }

        public Task AddAsync(
            Tenant tenant,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _tenants.Add(tenant);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeEventRepository : IEventRepository
    {
        public List<Event> Events { get; } = [];

        public Task<Event?> GetByIdAsync(
            TenantId tenantId,
            EventId eventId,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult(
                Events.FirstOrDefault(x =>
                    x.TenantId == tenantId && x.Id == eventId));
        }

        public Task AddAsync(
            Event @event,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Events.Add(@event);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeEndpointRepository : IEndpointRepository
    {
        private readonly List<Endpoint> _endpoints = [];

        public void AddRange(IEnumerable<Endpoint> endpoints)
            => _endpoints.AddRange(endpoints);

        public Task<Endpoint?> GetByIdAsync(
            TenantId tenantId,
            EndpointId endpointId,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult(
                _endpoints.FirstOrDefault(x =>
                    x.TenantId == tenantId &&
                    x.Id == endpointId &&
                    !x.IsDeleted));
        }

        public Task<IReadOnlyList<Endpoint>> ListAsync(
            TenantId tenantId,
            CancellationToken cancellationToken = default,
            int offset = 0, int? limit = null)
        {
            cancellationToken.ThrowIfCancellationRequested();

            IReadOnlyList<Endpoint> result = _endpoints
                .Where(x => x.TenantId == tenantId && !x.IsDeleted)
                .OrderByDescending(x => x.CreatedAt)
                .ThenByDescending(x => x.Id.Value)
                .Skip(offset)
                .Take(limit ?? int.MaxValue)
                .ToList();

            return Task.FromResult(result);
        }

        public Task AddAsync(
            Endpoint endpoint,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            _endpoints.Add(endpoint);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeDeliveryRepository : IDeliveryRepository
    {
        public List<Delivery> Deliveries { get; } = [];

        public Task<IReadOnlyList<Delivery>> ListAsync(
            TenantId tenantId, int offset, int limit, CancellationToken cancellationToken = default,
            EventId? eventId = null, EventFlow.Domain.Enums.DeliveryStatus? status = null) =>
            throw new NotSupportedException();

        public Task<Delivery?> GetByIdAsync(
            TenantId tenantId,
            DeliveryId deliveryId,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult(
                Deliveries.FirstOrDefault(x =>
                    x.TenantId == tenantId && x.Id == deliveryId));
        }

        public Task AddAsync(
            Delivery delivery,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            Deliveries.Add(delivery);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int SaveChangesCount { get; private set; }
        public int TransactionCount { get; private set; }

        public Task<int> SaveChangesAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();
            SaveChangesCount++;
            return Task.FromResult(1);
        }

        public async Task ExecuteInTransactionAsync(
            Func<CancellationToken, Task> operation,
            CancellationToken cancellationToken = default)
        {
            TransactionCount++;
            await operation(cancellationToken);
        }
    }
}
