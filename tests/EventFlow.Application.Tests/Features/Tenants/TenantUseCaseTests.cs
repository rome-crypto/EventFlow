using EventFlow.Application.Abstractions.Persistence;
using EventFlow.Application.Common;
using EventFlow.Application.Features.Tenants.Commands.CreateTenant;
using EventFlow.Application.Features.Tenants.Queries.GetTenant;
using EventFlow.Domain.Entities;
using EventFlow.Domain.ValueObjects;

namespace EventFlow.Application.Tests.Features.Tenants;

public sealed class TenantUseCaseTests
{
    [Fact]
    public async Task CreateTenant_ShouldCreateAndPersistTenant()
    {
        var repository = new FakeTenantRepository();
        var unitOfWork = new FakeUnitOfWork();
        var timeProvider = new FixedTimeProvider(
            new DateTimeOffset(2026, 11, 29, 10, 0, 0, TimeSpan.Zero));

        var handler = new CreateTenantHandler(
            repository,
            unitOfWork,
            timeProvider);

        var result = await handler.HandleAsync(
            new CreateTenantCommand("  Acme Inc.  "));

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        Assert.Equal("Acme Inc.", result.Value.Name);
        Assert.NotEqual(Guid.Empty, result.Value.Id);
        Assert.Equal(timeProvider.GetUtcNow(), result.Value.CreatedAt);

        Assert.Single(repository.Tenants);
        Assert.Equal(1, unitOfWork.SaveChangesCount);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task CreateTenant_ShouldReturnValidationErrorForInvalidName(
        string name)
    {
        var repository = new FakeTenantRepository();
        var unitOfWork = new FakeUnitOfWork();

        var handler = new CreateTenantHandler(
            repository,
            unitOfWork,
            TimeProvider.System);

        var result = await handler.HandleAsync(
            new CreateTenantCommand(name));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.Validation, result.Error!.Code);
        Assert.Empty(repository.Tenants);
        Assert.Equal(0, unitOfWork.SaveChangesCount);
    }

    [Fact]
    public async Task GetTenant_ShouldReturnTenant_WhenItExists()
    {
        var tenant = Tenant.Create(
            "Existing tenant",
            DateTimeOffset.UtcNow);

        var repository = new FakeTenantRepository();
        await repository.AddAsync(tenant);

        var handler = new GetTenantHandler(repository);

        var result = await handler.HandleAsync(
            new GetTenantQuery(tenant.Id.Value));

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        Assert.Equal(tenant.Id.Value, result.Value.Id);
        Assert.Equal(tenant.Name, result.Value.Name);
    }

    [Fact]
    public async Task GetTenant_ShouldReturnNotFound_WhenTenantDoesNotExist()
    {
        var repository = new FakeTenantRepository();
        var handler = new GetTenantHandler(repository);

        var tenantId = Guid.NewGuid();

        var result = await handler.HandleAsync(
            new GetTenantQuery(tenantId));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.TenantNotFound, result.Error!.Code);
    }

    [Fact]
    public async Task GetTenant_ShouldReturnValidationError_WhenIdIsEmpty()
    {
        var repository = new FakeTenantRepository();
        var handler = new GetTenantHandler(repository);

        var result = await handler.HandleAsync(
            new GetTenantQuery(Guid.Empty));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.Validation, result.Error!.Code);
        Assert.Empty(repository.Tenants);
    }

    private sealed class FakeTenantRepository : ITenantRepository
    {
        public List<Tenant> Tenants { get; } = [];

        public Task<Tenant?> GetByIdAsync(
            TenantId id,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult(
                Tenants.SingleOrDefault(tenant => tenant.Id == id));
        }

        public Task AddAsync(
            Tenant tenant,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            Tenants.Add(tenant);

            return Task.CompletedTask;
        }
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int SaveChangesCount { get; private set; }

        public Task<int> SaveChangesAsync(
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            SaveChangesCount++;

            return Task.FromResult(1);
        }

        public Task ExecuteInTransactionAsync(
            Func<CancellationToken, Task> operation,
            CancellationToken cancellationToken = default)
        {
            return operation(cancellationToken);
        }
    }

    private sealed class FixedTimeProvider(
        DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow()
            => utcNow;
    }
}