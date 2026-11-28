using EventFlow.Application.Abstractions.Persistence;
using EventFlow.Domain.Entities;
using EventFlow.Infrastructure.Persistence.Repositories;
using EventFlow.Infrastructure.Tests.Integration.Fixtures;
using Xunit;

namespace EventFlow.Infrastructure.Tests.Integration.Persistence;

[Collection(PostgreSqlCollection.Name)]
public sealed class UnitOfWorkTests(
    PostgreSqlFixture fixture)
{
    [Fact]
    public async Task ExecuteInTransactionAsync_ShouldCommit_WhenOperationSucceeds()
    {
        // Arrange
        var tenant = Tenant.Create(
            "transaction-commit-test",
            DateTimeOffset.UtcNow);

        await using var context = fixture.CreateContext();

        var repository = new TenantRepository(context);
        var unitOfWork = new UnitOfWork(context);

        // Act
        await unitOfWork.ExecuteInTransactionAsync(async cancellationToken =>
        {
            await repository.AddAsync(tenant, cancellationToken);

            await unitOfWork.SaveChangesAsync(cancellationToken);
        });

        // Assert
        await using var verificationContext = fixture.CreateContext();

        var actual = await verificationContext.Tenants.FindAsync(
            tenant.Id);

        Assert.NotNull(actual);
        Assert.Equal(tenant.Id, actual.Id);
    }

    [Fact]
    public async Task ExecuteInTransactionAsync_ShouldRollback_WhenOperationFails()
    {
        // Arrange
        var tenant = Tenant.Create(
            "transaction-rollback-test",
            DateTimeOffset.UtcNow);

        await using var context = fixture.CreateContext();

        var repository = new TenantRepository(context);
        var unitOfWork = new UnitOfWork(context);

        // Act
        await Assert.ThrowsAsync<InvalidOperationException>(
            async () =>
            {
                await unitOfWork.ExecuteInTransactionAsync(
                    async cancellationToken =>
                    {
                        await repository.AddAsync(
                            tenant,
                            cancellationToken);

                        await unitOfWork.SaveChangesAsync(
                            cancellationToken);

                        throw new InvalidOperationException(
                            "Simulated transaction failure.");
                    });
            });

        // Assert: проверяем через новый DbContext
        await using var verificationContext = fixture.CreateContext();

        var actual = await verificationContext.Tenants.FindAsync(
            tenant.Id);

        Assert.Null(actual);
    }
}