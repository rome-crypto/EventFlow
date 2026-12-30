using EventFlow.Domain.Entities;
using EventFlow.Domain.ValueObjects;
using EventFlow.Infrastructure.Tests.Integration.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace EventFlow.Infrastructure.Tests.Integration.Persistence;

public sealed class DeliveryOutboxMigrationTests(PostgreSqlFixture database)
    : IClassFixture<PostgreSqlFixture>
{
    [Fact]
    public async Task UpgradeQueuesExistingPendingDeliveriesWithoutRequeuingCompletedDeliveries()
    {
        await using var oldDb = database.CreateContext();
        var now = DateTimeOffset.UtcNow;
        var tenant = Tenant.Create("existing-outbox-tenant", now);
        var endpoint = Endpoint.Create(tenant.Id, WebhookUrl.Create("https://example.com/webhook"), now);
        var @event = Event.Create(tenant.Id, EventType.Create("order.created"),
            DeliveryPayload.Create("{}"), now, now);
        var pending = Delivery.Create(tenant.Id, @event.Id, endpoint.Id, now);
        var completed = Delivery.Create(tenant.Id, @event.Id, endpoint.Id, now);
        var attempt = completed.StartAttempt(now);
        completed.MarkAttemptSucceeded(attempt.Id, now, 204);
        oldDb.AddRange(tenant, endpoint, @event, pending, completed);
        await oldDb.SaveChangesAsync();
        await oldDb.GetService<IMigrator>().MigrateAsync("20261130034645_EndpointSoftDelete");

        await using var upgradedDb = database.CreateContext();
        await upgradedDb.Database.MigrateAsync();
        var message = Assert.Single(await upgradedDb.DeliveryOutbox.ToListAsync());
        Assert.Equal(pending.Id, message.DeliveryId);
        Assert.Equal(tenant.Id, message.TenantId);
        Assert.Null(message.PublishedAt);
    }
}
