using EventFlow.Domain.Entities;
using EventFlow.Domain.ValueObjects;
using EventFlow.Infrastructure.Persistence;
using EventFlow.Infrastructure.Tests.Integration.Fixtures;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EventFlow.Infrastructure.Tests.Integration.Persistence;

[Collection(PostgreSqlCollection.Name)]
public sealed class TenantForeignKeyTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task SaveChanges_ShouldRejectDelivery_WhenEventBelongsToAnotherTenant()
    {
        var now = DateTimeOffset.UtcNow;

        var deliveryTenant = Tenant.Create("fk-event-delivery-tenant", now);
        var eventTenant = Tenant.Create("fk-event-owner-tenant", now);

        var @event = Event.Create(
            eventTenant.Id,
            EventType.Create("order.created"),
            DeliveryPayload.Create("""{"orderId":111}"""),
            now,
            now);

        var endpoint = Endpoint.Create(
            deliveryTenant.Id,
            WebhookUrl.Create("https://example.com/fk-event"),
            now);

        var delivery = Delivery.Create(
            deliveryTenant.Id,
            @event.Id,
            endpoint.Id,
            now);

        await using var context = fixture.CreateContext();

        await context.Tenants.AddRangeAsync(
            deliveryTenant,
            eventTenant);

        await context.Events.AddAsync(@event);
        await context.Endpoints.AddAsync(endpoint);

        await context.SaveChangesAsync();

        await context.Deliveries.AddAsync(delivery);

        await Assert.ThrowsAsync<DbUpdateException>(
            () => context.SaveChangesAsync());
    }

    [Fact]
    public async Task SaveChanges_ShouldRejectDelivery_WhenEndpointBelongsToAnotherTenant()
    {
        var now = DateTimeOffset.UtcNow;

        var deliveryTenant = Tenant.Create("fk-endpoint-delivery-tenant", now);
        var endpointTenant = Tenant.Create("fk-endpoint-owner-tenant", now);

        var @event = Event.Create(
            deliveryTenant.Id,
            EventType.Create("order.created"),
            DeliveryPayload.Create("""{"orderId":222}"""),
            now,
            now);

        var endpoint = Endpoint.Create(
            endpointTenant.Id,
            WebhookUrl.Create("https://example.com/fk-endpoint"),
            now);

        var delivery = Delivery.Create(
            deliveryTenant.Id,
            @event.Id,
            endpoint.Id,
            now);

        await using var context = fixture.CreateContext();

        await context.Tenants.AddRangeAsync(
            deliveryTenant,
            endpointTenant);

        await context.Events.AddAsync(@event);
        await context.Endpoints.AddAsync(endpoint);

        await context.SaveChangesAsync();

        await context.Deliveries.AddAsync(delivery);

        await Assert.ThrowsAsync<DbUpdateException>(
            () => context.SaveChangesAsync());
    }
}
