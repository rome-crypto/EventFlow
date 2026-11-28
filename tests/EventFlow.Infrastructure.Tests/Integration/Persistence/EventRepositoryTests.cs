using EventFlow.Domain.Entities;
using EventFlow.Domain.ValueObjects;
using EventFlow.Infrastructure.Persistence.Repositories;
using EventFlow.Infrastructure.Tests.Integration.Fixtures;
using Xunit;

namespace EventFlow.Infrastructure.Tests.Integration.Persistence;

[Collection(PostgreSqlCollection.Name)]
public sealed class EventRepositoryTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task AddAsync_ShouldPersistEvent()
    {
        var now = DateTimeOffset.UtcNow;
        var tenant = Tenant.Create("event-persistence-test", now);

        Event @event = Event.Create(
            tenant.Id,
            EventType.Create("order.created"),
            DeliveryPayload.Create("""{"orderId":123}"""),
            now,
            now);

        await using (var context = fixture.CreateContext())
        {
            await context.Tenants.AddAsync(tenant);
            await context.SaveChangesAsync();

            var repository = new EventRepository(context);

            await repository.AddAsync(@event);
            await context.SaveChangesAsync();
        }

        await using var verificationContext = fixture.CreateContext();

        var verificationRepository =
            new EventRepository(verificationContext);

        var actual = await verificationRepository.GetByIdAsync(
            tenant.Id,
            @event.Id);

        Assert.NotNull(actual);
        Assert.Equal(@event.Id, actual.Id);
        Assert.Equal(tenant.Id, actual.TenantId);
        Assert.Equal("order.created", actual.EventType.Value);
        Assert.True(System.Text.Json.Nodes.JsonNode.DeepEquals(System.Text.Json.Nodes.JsonNode.Parse("""{"orderId":123}"""), System.Text.Json.Nodes.JsonNode.Parse(actual.Payload.Json)));
    }

    [Fact]
    public async Task GetByIdAsync_ShouldReturnNull_WhenTenantDoesNotOwnEvent()
    {
        var now = DateTimeOffset.UtcNow;

        var ownerTenant = Tenant.Create("event-owner-test", now);
        var foreignTenant = Tenant.Create("event-foreign-test", now);

        var @event = Event.Create(
            ownerTenant.Id,
            EventType.Create("order.created"),
            DeliveryPayload.Create("""{"orderId":456}"""),
            now,
            now);

        await using (var context = fixture.CreateContext())
        {
            await context.Tenants.AddRangeAsync(
                ownerTenant,
                foreignTenant);

            await context.Events.AddAsync(@event);

            await context.SaveChangesAsync();
        }

        await using var verificationContext = fixture.CreateContext();

        var repository = new EventRepository(verificationContext);

        var result = await repository.GetByIdAsync(
            foreignTenant.Id,
            @event.Id);

        Assert.Null(result);
    }
}


