using EventFlow.Domain.Entities;
using EventFlow.Domain.ValueObjects;
using EventFlow.Infrastructure.Persistence.Repositories;
using EventFlow.Infrastructure.Tests.Integration.Fixtures;
using Xunit;

namespace EventFlow.Infrastructure.Tests.Integration.Persistence;

[Collection(PostgreSqlCollection.Name)]
public sealed class EndpointRepositoryTests(PostgreSqlFixture fixture)
{
    [Fact]
    public async Task AddAsync_ShouldPersistEndpoint()
    {
        var now = DateTimeOffset.UtcNow;

        var tenant = Tenant.Create("endpoint-persistence-test", now);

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
    }

    [Fact]
    public async Task GetByIdAsync_ShouldReturnNull_WhenTenantDoesNotOwnEndpoint()
    {
        var now = DateTimeOffset.UtcNow;

        var ownerTenant = Tenant.Create("endpoint-owner-test", now);
        var foreignTenant = Tenant.Create("endpoint-foreign-test", now);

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
}
