
using EventFlow.Domain.Entities;
using EventFlow.Domain.ValueObjects;
using EventFlow.Infrastructure.Persistence.Repositories;
using EventFlow.Infrastructure.Tests.Integration.Fixtures;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EventFlow.Infrastructure.Tests.Integration.Persistence;

[Collection(PostgreSqlCollection.Name)]
public sealed class EndpointRepositoryTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task AddAsync_ShouldPersistEndpoint()
    {
        var now = DateTimeOffset.UtcNow;

        var tenant = Tenant.Create(
            $"endpoint-persistence-{Guid.NewGuid():N}",
            now);

        var endpoint = Endpoint.Create(
            tenant.Id,
            WebhookUrl.Create("https://example.com/webhook"),
            now);

        await using (var context = fixture.CreateContext())
        {
            await context.Tenants.AddAsync(tenant);
            await context.SaveChangesAsync();

            var repository = new EndpointRepository(context);

            await repository.AddAsync(endpoint);
            await context.SaveChangesAsync();
        }

        await using var verificationContext = fixture.CreateContext();

        var verificationRepository =
            new EndpointRepository(verificationContext);

        var actual = await verificationRepository.GetByIdAsync(
            tenant.Id,
            endpoint.Id);

        Assert.NotNull(actual);
        Assert.Equal(endpoint.Id, actual.Id);
        Assert.Equal(tenant.Id, actual.TenantId);
        Assert.Equal(
            "https://example.com/webhook",
            actual.Url.Value);
        Assert.True(actual.IsActive);
        Assert.False(actual.IsDeleted);
    }

    [Fact]
    public async Task GetByIdAsync_ShouldReturnNull_WhenTenantDoesNotOwnEndpoint()
    {
        var now = DateTimeOffset.UtcNow;

        var ownerTenant = Tenant.Create(
            $"endpoint-owner-{Guid.NewGuid():N}",
            now);

        var foreignTenant = Tenant.Create(
            $"endpoint-foreign-{Guid.NewGuid():N}",
            now);

        var endpoint = Endpoint.Create(
            ownerTenant.Id,
            WebhookUrl.Create("https://example.com/foreign"),
            now);

        await using (var context = fixture.CreateContext())
        {
            await context.Tenants.AddRangeAsync(
                ownerTenant,
                foreignTenant);

            await context.Endpoints.AddAsync(endpoint);

            await context.SaveChangesAsync();
        }

        await using var verificationContext = fixture.CreateContext();

        var repository = new EndpointRepository(verificationContext);

        var result = await repository.GetByIdAsync(
            foreignTenant.Id,
            endpoint.Id);

        Assert.Null(result);
    }

    [Fact]
    public async Task GetByIdAsync_ShouldReturnNull_WhenEndpointIsDeleted()
    {
        var now = DateTimeOffset.UtcNow;

        var tenant = Tenant.Create(
            $"endpoint-deleted-{Guid.NewGuid():N}",
            now);

        var endpoint = Endpoint.Create(
            tenant.Id,
            WebhookUrl.Create("https://example.com/deleted"),
            now);

        endpoint.Delete();

        await using (var context = fixture.CreateContext())
        {
            await context.Tenants.AddAsync(tenant);
            await context.Endpoints.AddAsync(endpoint);
            await context.SaveChangesAsync();
        }

        await using var verificationContext = fixture.CreateContext();

        var repository = new EndpointRepository(verificationContext);

        var result = await repository.GetByIdAsync(
            tenant.Id,
            endpoint.Id);

        Assert.Null(result);
    }

    [Fact]
    public async Task ListAsync_ShouldExcludeDeletedEndpoints()
    {
        var now = DateTimeOffset.UtcNow;

        var tenant = Tenant.Create(
            $"endpoint-list-{Guid.NewGuid():N}",
            now);

        var activeEndpoint = Endpoint.Create(
            tenant.Id,
            WebhookUrl.Create("https://example.com/active"),
            now);

        var deletedEndpoint = Endpoint.Create(
            tenant.Id,
            WebhookUrl.Create("https://example.com/deleted"),
            now.AddSeconds(1));

        deletedEndpoint.Delete();

        await using (var context = fixture.CreateContext())
        {
            await context.Tenants.AddAsync(tenant);

            await context.Endpoints.AddRangeAsync(
                activeEndpoint,
                deletedEndpoint);

            await context.SaveChangesAsync();
        }

        await using var verificationContext = fixture.CreateContext();

        var repository = new EndpointRepository(verificationContext);

        var result = await repository.ListAsync(tenant.Id);

        Assert.Single(result);
        Assert.Equal(activeEndpoint.Id, result[0].Id);
        Assert.False(result[0].IsDeleted);
    }

    [Fact]
    public async Task ListAsync_ShouldReturnOnlyEndpointsForTenant()
    {
        var now = DateTimeOffset.UtcNow;

        var tenant = Tenant.Create(
            $"endpoint-list-owner-{Guid.NewGuid():N}",
            now);

        var foreignTenant = Tenant.Create(
            $"endpoint-list-foreign-{Guid.NewGuid():N}",
            now);

        var ownEndpoint = Endpoint.Create(
            tenant.Id,
            WebhookUrl.Create("https://example.com/own"),
            now);

        var foreignEndpoint = Endpoint.Create(
            foreignTenant.Id,
            WebhookUrl.Create("https://example.com/foreign"),
            now);

        await using (var context = fixture.CreateContext())
        {
            await context.Tenants.AddRangeAsync(
                tenant,
                foreignTenant);

            await context.Endpoints.AddRangeAsync(
                ownEndpoint,
                foreignEndpoint);

            await context.SaveChangesAsync();
        }

        await using var verificationContext = fixture.CreateContext();

        var repository = new EndpointRepository(verificationContext);

        var result = await repository.ListAsync(tenant.Id);

        Assert.Single(result);
        Assert.Equal(ownEndpoint.Id, result[0].Id);
        Assert.Equal(tenant.Id, result[0].TenantId);
    }

    [Fact]
    public async Task DeleteEndpoint_ShouldPersistInactiveAndDeletedState()
    {
        var now = DateTimeOffset.UtcNow;

        var tenant = Tenant.Create(
            $"endpoint-delete-state-{Guid.NewGuid():N}",
            now);

        var endpoint = Endpoint.Create(
            tenant.Id,
            WebhookUrl.Create("https://example.com/delete-state"),
            now);

        await using (var context = fixture.CreateContext())
        {
            await context.Tenants.AddAsync(tenant);
            await context.Endpoints.AddAsync(endpoint);
            await context.SaveChangesAsync();

            var repository = new EndpointRepository(context);

            var loaded = await repository.GetByIdAsync(
                tenant.Id,
                endpoint.Id);

            Assert.NotNull(loaded);

            loaded.Delete();

            await context.SaveChangesAsync();
        }

        await using var verificationContext = fixture.CreateContext();

        var persisted = await verificationContext.Endpoints
            .IgnoreQueryFilters()
            .SingleAsync(x => x.Id == endpoint.Id);

        Assert.False(persisted.IsActive);
        Assert.True(persisted.IsDeleted);
    }

    [Fact]
    public async Task DeleteEndpoint_ShouldPreserveDeliveryAndAttemptHistory()
    {
        var now = DateTimeOffset.UtcNow;

        var tenant = Tenant.Create(
            $"endpoint-delete-history-{Guid.NewGuid():N}",
            now);

        var @event = Event.Create(
            tenant.Id,
            EventType.Create("order.created"),
            DeliveryPayload.Create("""{"orderId":123}"""),
            now,
            now);

        var endpoint = Endpoint.Create(
            tenant.Id,
            WebhookUrl.Create("https://example.com/history"),
            now);

        var delivery = Delivery.Create(
            tenant.Id,
            @event.Id,
            endpoint.Id,
            now);

        var attempt = delivery.StartAttempt(now.AddSeconds(1));

        delivery.MarkAttemptSucceeded(
            attempt.Id,
            now.AddSeconds(2),
            200);

        await using (var context = fixture.CreateContext())
        {
            await context.Tenants.AddAsync(tenant);
            await context.Events.AddAsync(@event);
            await context.Endpoints.AddAsync(endpoint);
            await context.SaveChangesAsync();

            await context.Deliveries.AddAsync(delivery);
            await context.SaveChangesAsync();

            var repository = new EndpointRepository(context);

            var loaded = await repository.GetByIdAsync(
                tenant.Id,
                endpoint.Id);

            Assert.NotNull(loaded);

            loaded.Delete();

            await context.SaveChangesAsync();
        }

        await using var verificationContext = fixture.CreateContext();

        var persistedEndpoint = await verificationContext.Endpoints
            .IgnoreQueryFilters()
            .SingleAsync(x => x.Id == endpoint.Id);

        Assert.True(persistedEndpoint.IsDeleted);
        Assert.False(persistedEndpoint.IsActive);

        var persistedDelivery = await verificationContext.Deliveries
            .Include(x => x.Attempts)
            .SingleAsync(x => x.Id == delivery.Id);

        Assert.Equal(delivery.Id, persistedDelivery.Id);
        Assert.Equal(endpoint.Id, persistedDelivery.EndpointId);
        Assert.Equal(1, persistedDelivery.AttemptCount);
        Assert.Single(persistedDelivery.Attempts);

        var persistedAttempt = persistedDelivery.Attempts.Single();

        Assert.Equal(attempt.Id, persistedAttempt.Id);
        Assert.Equal(200, persistedAttempt.HttpStatusCode);
        Assert.Equal(TimeSpan.FromSeconds(1), persistedAttempt.Duration);
    }
}
