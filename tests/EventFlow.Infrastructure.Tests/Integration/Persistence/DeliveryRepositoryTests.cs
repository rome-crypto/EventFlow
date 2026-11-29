using EventFlow.Domain.Entities;
using EventFlow.Domain.ValueObjects;
using EventFlow.Infrastructure.Persistence.Repositories;
using EventFlow.Infrastructure.Tests.Integration.Fixtures;
using Xunit;

namespace EventFlow.Infrastructure.Tests.Integration.Persistence;

[Collection(PostgreSqlCollection.Name)]
public sealed class DeliveryRepositoryTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task AddAsync_ShouldPersistDeliveryWithAttempts()
    {
        var now = DateTimeOffset.UtcNow;

        var tenant = Tenant.Create("delivery-persistence-test", now);

        var @event = Event.Create(
            tenant.Id,
            EventType.Create("order.created"),
            DeliveryPayload.Create("""{"orderId":789}"""),
            now,
            now);

        var endpoint = Endpoint.Create(
            tenant.Id,
            WebhookUrl.Create("https://example.com/delivery"),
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

            var repository = new DeliveryRepository(context);

            await repository.AddAsync(delivery);
            await context.SaveChangesAsync();
        }

        await using var verificationContext = fixture.CreateContext();

        var verificationRepository =
            new DeliveryRepository(verificationContext);

        var actual = await verificationRepository.GetByIdAsync(
            tenant.Id,
            delivery.Id);

        Assert.NotNull(actual);
        Assert.Equal(delivery.Id, actual.Id);
        Assert.Equal(tenant.Id, actual.TenantId);
        Assert.Equal(@event.Id, actual.EventId);
        Assert.Equal(endpoint.Id, actual.EndpointId);
        Assert.Equal(1, actual.AttemptCount);

        var persistedAttempt = Assert.Single(actual.Attempts);

        Assert.Equal(attempt.Id, persistedAttempt.Id);
        Assert.Equal(1, persistedAttempt.AttemptNumber);
        Assert.Equal(200, persistedAttempt.HttpStatusCode);
        Assert.Equal(TimeSpan.FromSeconds(1), persistedAttempt.Duration);
    }

    [Fact]
    public async Task GetByIdAsync_ShouldReturnNull_WhenTenantDoesNotOwnDelivery()
    {
        var now = DateTimeOffset.UtcNow;

        var ownerTenant = Tenant.Create("delivery-owner-test", now);
        var foreignTenant = Tenant.Create("delivery-foreign-test", now);

        var @event = Event.Create(
            ownerTenant.Id,
            EventType.Create("order.created"),
            DeliveryPayload.Create("""{"orderId":999}"""),
            now,
            now);

        var endpoint = Endpoint.Create(
            ownerTenant.Id,
            WebhookUrl.Create("https://example.com/delivery-isolation"),
            now);

        var delivery = Delivery.Create(
            ownerTenant.Id,
            @event.Id,
            endpoint.Id,
            now);

        await using (var context = fixture.CreateContext())
        {
            await context.Tenants.AddRangeAsync(
                ownerTenant,
                foreignTenant);

            await context.Events.AddAsync(@event);
            await context.Endpoints.AddAsync(endpoint);
            await context.Deliveries.AddAsync(delivery);

            await context.SaveChangesAsync();
        }

        await using var verificationContext = fixture.CreateContext();

        var repository = new DeliveryRepository(verificationContext);

        var result = await repository.GetByIdAsync(
            foreignTenant.Id,
            delivery.Id);

        Assert.Null(result);
    }
}
