using EventFlow.Application.Features.Events.Commands.PublishEvent;
using EventFlow.Domain.Entities;
using EventFlow.Domain.ValueObjects;
using EventFlow.Infrastructure.Persistence.Repositories;
using EventFlow.Infrastructure.Tests.Integration.Fixtures;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace EventFlow.Infrastructure.Tests.Integration.Persistence;

// Separate database: the failure scenario deliberately restricts delivery inserts.
public sealed class PublishEventTransactionTests(PostgreSqlFixture database)
    : IClassFixture<PostgreSqlFixture>
{
    [Fact]
    public async Task OutboxInsertFailureRollsBackEventAndDelivery()
    {
        var now = DateTimeOffset.UtcNow;
        var tenant = Tenant.Create("outbox-transaction", now);
        var endpoint = Endpoint.Create(tenant.Id, WebhookUrl.Create("https://example.com/outbox"), now);
        await using var db = database.CreateContext();
        db.AddRange(tenant, endpoint);
        await db.SaveChangesAsync();
        await db.Database.ExecuteSqlRawAsync(
            "ALTER TABLE delivery_outbox ADD CONSTRAINT reject_new_outbox_entry CHECK (false) NOT VALID");

        try
        {
            var handler = new PublishEventHandler(
                new TenantRepository(db), new EventRepository(db),
                new EndpointRepository(db), new DeliveryRepository(db),
                new DeliveryOutbox(db), new PublicationKeys(db), new UnitOfWork(db), TimeProvider.System);
            var error = await Assert.ThrowsAsync<DbUpdateException>(() => handler.HandleAsync(
                new PublishEventCommand(tenant.Id.Value, "order.created", """{"orderId":123}""")));
            var postgres = Assert.IsType<PostgresException>(error.InnerException);
            Assert.Equal("reject_new_outbox_entry", postgres.ConstraintName);

            await using var verify = database.CreateContext();
            Assert.False(await verify.Events.AnyAsync(e => e.TenantId == tenant.Id));
            Assert.False(await verify.Deliveries.AnyAsync(d => d.TenantId == tenant.Id));
            Assert.False(await verify.DeliveryOutbox.AnyAsync(m => m.TenantId == tenant.Id));
        }
        finally
        {
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE delivery_outbox DROP CONSTRAINT reject_new_outbox_entry");
        }
    }

    [Fact]
    public async Task PublishEvent_CommitsTogetherAndRollsBackWhenDeliveryInsertFails()
    {
        var now = DateTimeOffset.UtcNow;
        var tenant = Tenant.Create("publish-transaction", now);
        var first = Endpoint.Create(tenant.Id, WebhookUrl.Create("https://example.com/a"), now);
        var second = Endpoint.Create(tenant.Id, WebhookUrl.Create("https://example.com/b"), now);
        await using (var setup = database.CreateContext())
        {
            setup.AddRange(tenant, first, second);
            await setup.SaveChangesAsync();
        }

        async Task<Guid> PublishAsync()
        {
            await using var db = database.CreateContext();
            var handler = new PublishEventHandler(
                new TenantRepository(db), new EventRepository(db),
                new EndpointRepository(db), new DeliveryRepository(db),
                new DeliveryOutbox(db), new PublicationKeys(db), new UnitOfWork(db), TimeProvider.System);
            var result = await handler.HandleAsync(
                new PublishEventCommand(tenant.Id.Value, "order.created", """{"orderId":123}"""));
            Assert.True(result.IsSuccess);
            return result.Value!.Id;
        }

        var committedId = await PublishAsync();
        await using (var setup = database.CreateContext())
        {
            await setup.Database.ExecuteSqlRawAsync(
                "ALTER TABLE deliveries ADD CONSTRAINT reject_new_delivery CHECK (false) NOT VALID");
        }

        var error = await Assert.ThrowsAsync<DbUpdateException>(PublishAsync);
        var postgres = Assert.IsType<PostgresException>(error.InnerException);
        Assert.Equal("reject_new_delivery", postgres.ConstraintName);

        await using var verify = database.CreateContext();
        var saved = Assert.Single(await verify.Events.Where(e => e.TenantId == tenant.Id).ToListAsync());
        Assert.Equal(committedId, saved.Id.Value);
        var deliveries = await verify.Deliveries.Where(d => d.TenantId == tenant.Id).ToListAsync();
        Assert.All(deliveries, delivery => Assert.Equal(saved.Id, delivery.EventId));
        Assert.Equal(2, deliveries.Count);
        Assert.Contains(deliveries, d => d.EndpointId == first.Id);
        Assert.Contains(deliveries, d => d.EndpointId == second.Id);
        var messages = await verify.DeliveryOutbox.Where(m => m.TenantId == tenant.Id).ToListAsync();
        Assert.Equal(2, messages.Count);
        Assert.All(deliveries, delivery => Assert.Contains(messages, m => m.DeliveryId == delivery.Id));
    }
}
