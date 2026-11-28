using EventFlow.Domain.Entities;
using EventFlow.Infrastructure.Persistence.Repositories;
using EventFlow.Infrastructure.Tests.Integration.Fixtures;
using Xunit;

namespace EventFlow.Infrastructure.Tests.Integration.Persistence;

[Collection(PostgreSqlCollection.Name)]
public sealed class TenantRepositoryTests(
    PostgreSqlFixture fixture)
{
    [Fact]
    public async Task AddAsync_ShouldPersistTenant()
    {
        // Arrange
        var tenant = Tenant.Create(
            "integration-test-tenant",
            DateTimeOffset.UtcNow);

        await using (var context = fixture.CreateContext())
        {
            var repository = new TenantRepository(context);

            await repository.AddAsync(tenant);
            await context.SaveChangesAsync();
        }

        // Act
        await using var verificationContext = fixture.CreateContext();

        var verificationRepository =
            new TenantRepository(verificationContext);

        var actual = await verificationRepository.GetByIdAsync(
            tenant.Id);

        // Assert
        Assert.NotNull(actual);
        Assert.Equal(tenant.Id, actual.Id);
        Assert.Equal("integration-test-tenant", actual.Name);
    }

    [Fact]
    public async Task GetByIdAsync_ShouldReturnNull_WhenTenantDoesNotExist()
    {
        // Arrange
        await using var context = fixture.CreateContext();

        var repository = new TenantRepository(context);

        var unknownId = Domain.ValueObjects.TenantId.New();

        // Act
        var result = await repository.GetByIdAsync(unknownId);

        // Assert
        Assert.Null(result);
    }
}