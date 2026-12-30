using EventFlow.Application.Abstractions.Persistence;
using EventFlow.Application.Common;
using EventFlow.Application.Features.Endpoints.Commands.ActivateEndpoint;
using EventFlow.Application.Features.Endpoints.Commands.DeactivateEndpoint;
using EventFlow.Application.Features.Endpoints.Commands.RegisterEndpoint;
using EventFlow.Application.Features.Endpoints.Commands.UpdateEndpoint;
using EventFlow.Application.Features.Endpoints.Queries.GetEndpoint;
using EventFlow.Domain.Entities;
using EventFlow.Domain.ValueObjects;
using EventFlow.Application.Features.Endpoints.Commands.DeleteEndpoint;
using EventFlow.Application.Features.Endpoints.Queries.ListEndpoints;

namespace EventFlow.Application.Tests.Features.Endpoints;

public sealed class EndpointUseCaseTests
{
    private static readonly DateTimeOffset FixedUtcNow =
        new(2026, 11, 30, 2, 0, 0, TimeSpan.Zero);

    private static readonly Guid TenantGuid =
        Guid.Parse("11111111-1111-1111-1111-111111111111");

    private static readonly Guid OtherTenantGuid =
        Guid.Parse("22222222-2222-2222-2222-222222222222");

    private static readonly Guid EndpointGuid =
        Guid.Parse("33333333-3333-3333-3333-333333333333");

    private static readonly Guid OtherEndpointGuid =
        Guid.Parse("44444444-4444-4444-4444-444444444444");

    private const string ValidUrl = "https://example.com/webhook";
    private const string UpdatedUrl = "https://example.org/new-webhook";

    // RegisterEndpoint

    [Fact]
    public async Task EndpointCommands_RejectOversizedUrlsBeforePersistence()
    {
        var tenant = Tenant.Create("Test tenant", FixedUtcNow);
        var tenants = new FakeTenantRepository();
        await tenants.AddAsync(tenant);
        var endpoints = new FakeEndpointRepository();
        var unit = new FakeUnitOfWork();
        var register = new RegisterEndpointHandler(tenants, endpoints, unit, new FixedTimeProvider(FixedUtcNow));
        var update = new UpdateEndpointHandler(endpoints, unit);
        var url = ValidUrl.PadRight(WebhookUrl.MaxLength, 'a');

        var created = await register.HandleAsync(new(tenant.Id.Value, url));
        Assert.True(created.IsSuccess);
        var rejected = await register.HandleAsync(new(tenant.Id.Value, url + "a"));
        var unchanged = await update.HandleAsync(new(tenant.Id.Value, created.Value!.Id, url + "a"));

        Assert.Equal(ErrorCodes.Validation, rejected.Error?.Code);
        Assert.Equal(ErrorCodes.Validation, unchanged.Error?.Code);
        Assert.Equal(url, Assert.Single(endpoints.Endpoints).Url.Value);
        Assert.Equal(1, unit.SaveChangesCount);
    }

    [Fact]
    public async Task RegisterEndpoint_ShouldCreateAndPersistEndpoint()
    {
        var tenantRepository = new FakeTenantRepository();
        var tenant = Tenant.Create("Test tenant", FixedUtcNow);

        await tenantRepository.AddAsync(tenant);

        var endpointRepository = new FakeEndpointRepository();
        var unitOfWork = new FakeUnitOfWork();

        var handler = new RegisterEndpointHandler(
            tenantRepository,
            endpointRepository,
            unitOfWork,
            new FixedTimeProvider(FixedUtcNow));

        var result = await handler.HandleAsync(
            new RegisterEndpointCommand(
                tenant.Id.Value,
                ValidUrl));

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);

        Assert.NotEqual(Guid.Empty, result.Value.Id);
        Assert.Equal(tenant.Id.Value, result.Value.TenantId);
        Assert.Equal(ValidUrl, result.Value.Url);
        Assert.True(result.Value.IsActive);
        Assert.Equal(FixedUtcNow, result.Value.CreatedAt);

        Assert.Single(endpointRepository.Endpoints);
        Assert.Equal(1, unitOfWork.SaveChangesCount);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("not-a-url")]
    [InlineData("ftp://example.com/webhook")]
    public async Task RegisterEndpoint_ShouldReturnValidationError_WhenUrlIsInvalid(
        string url)
    {
        var tenantRepository = new FakeTenantRepository();
        var endpointRepository = new FakeEndpointRepository();
        var unitOfWork = new FakeUnitOfWork();

        var handler = new RegisterEndpointHandler(
            tenantRepository,
            endpointRepository,
            unitOfWork,
            TimeProvider.System);

        var result = await handler.HandleAsync(
            new RegisterEndpointCommand(
                TenantGuid,
                url));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.Validation, result.Error!.Code);

        Assert.Empty(endpointRepository.Endpoints);
        Assert.Equal(0, unitOfWork.SaveChangesCount);
    }

    [Fact]
    public async Task RegisterEndpoint_ShouldReturnValidationError_WhenTenantIdIsEmpty()
    {
        var tenantRepository = new FakeTenantRepository();
        var endpointRepository = new FakeEndpointRepository();
        var unitOfWork = new FakeUnitOfWork();

        var handler = new RegisterEndpointHandler(
            tenantRepository,
            endpointRepository,
            unitOfWork,
            TimeProvider.System);

        var result = await handler.HandleAsync(
            new RegisterEndpointCommand(
                Guid.Empty,
                ValidUrl));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.Validation, result.Error!.Code);
        Assert.Empty(endpointRepository.Endpoints);
        Assert.Equal(0, unitOfWork.SaveChangesCount);
    }

    [Fact]
    public async Task RegisterEndpoint_ShouldReturnTenantNotFound_WhenTenantDoesNotExist()
    {
        var tenantRepository = new FakeTenantRepository();
        var endpointRepository = new FakeEndpointRepository();
        var unitOfWork = new FakeUnitOfWork();

        var handler = new RegisterEndpointHandler(
            tenantRepository,
            endpointRepository,
            unitOfWork,
            TimeProvider.System);

        var result = await handler.HandleAsync(
            new RegisterEndpointCommand(
                TenantGuid,
                ValidUrl));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.TenantNotFound, result.Error!.Code);
        Assert.Empty(endpointRepository.Endpoints);
        Assert.Equal(0, unitOfWork.SaveChangesCount);
    }

    // UpdateEndpoint

    [Fact]
    public async Task UpdateEndpoint_ShouldUpdateUrlAndPersist()
    {
        var endpoint = CreateEndpoint();

        var endpointRepository = new FakeEndpointRepository();
        await endpointRepository.AddAsync(endpoint);

        var unitOfWork = new FakeUnitOfWork();

        var handler = new UpdateEndpointHandler(
            endpointRepository,
            unitOfWork);

        var result = await handler.HandleAsync(
            new UpdateEndpointCommand(
                TenantGuid,
                endpoint.Id.Value,
                UpdatedUrl));

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);

        Assert.Equal(UpdatedUrl, result.Value.Url);
        Assert.Equal(endpoint.Id.Value, result.Value.Id);
        Assert.Equal(TenantGuid, result.Value.TenantId);
        Assert.True(result.Value.IsActive);

        Assert.Equal(UpdatedUrl, endpoint.Url.Value);
        Assert.Equal(1, unitOfWork.SaveChangesCount);
    }

    [Theory]
    [InlineData("")]
    [InlineData("invalid")]
    [InlineData("ftp://example.com")]
    public async Task UpdateEndpoint_ShouldReturnValidationError_WhenUrlIsInvalid(
        string url)
    {
        var endpoint = CreateEndpoint();

        var endpointRepository = new FakeEndpointRepository();
        await endpointRepository.AddAsync(endpoint);

        var unitOfWork = new FakeUnitOfWork();

        var handler = new UpdateEndpointHandler(
            endpointRepository,
            unitOfWork);

        var result = await handler.HandleAsync(
            new UpdateEndpointCommand(
                TenantGuid,
                endpoint.Id.Value,
                url));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.Validation, result.Error!.Code);

        Assert.Equal(ValidUrl, endpoint.Url.Value);
        Assert.Equal(0, unitOfWork.SaveChangesCount);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task UpdateEndpoint_ShouldReturnValidationError_WhenIdsAreEmpty(
        bool emptyTenantId,
        bool emptyEndpointId)
    {
        var endpointRepository = new FakeEndpointRepository();
        var unitOfWork = new FakeUnitOfWork();

        var handler = new UpdateEndpointHandler(
            endpointRepository,
            unitOfWork);

        var result = await handler.HandleAsync(
            new UpdateEndpointCommand(
                emptyTenantId ? Guid.Empty : TenantGuid,
                emptyEndpointId ? Guid.Empty : EndpointGuid,
                ValidUrl));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.Validation, result.Error!.Code);
        Assert.Equal(0, unitOfWork.SaveChangesCount);
    }

    [Fact]
    public async Task UpdateEndpoint_ShouldReturnNotFound_WhenEndpointDoesNotExist()
    {
        var endpointRepository = new FakeEndpointRepository();
        var unitOfWork = new FakeUnitOfWork();

        var handler = new UpdateEndpointHandler(
            endpointRepository,
            unitOfWork);

        var result = await handler.HandleAsync(
            new UpdateEndpointCommand(
                TenantGuid,
                EndpointGuid,
                UpdatedUrl));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.EndpointNotFound, result.Error!.Code);
        Assert.Equal(0, unitOfWork.SaveChangesCount);
    }

    [Fact]
    public async Task UpdateEndpoint_ShouldNotModifyEndpointOfAnotherTenant()
    {
        var endpoint = CreateEndpoint(OtherTenantGuid);

        var endpointRepository = new FakeEndpointRepository();
        await endpointRepository.AddAsync(endpoint);

        var unitOfWork = new FakeUnitOfWork();

        var handler = new UpdateEndpointHandler(
            endpointRepository,
            unitOfWork);

        var result = await handler.HandleAsync(
            new UpdateEndpointCommand(
                TenantGuid,
                EndpointGuid,
                UpdatedUrl));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.EndpointNotFound, result.Error!.Code);

        Assert.Equal(ValidUrl, endpoint.Url.Value);
        Assert.Equal(0, unitOfWork.SaveChangesCount);
    }

    // ActivateEndpoint

    [Fact]
    public async Task ActivateEndpoint_ShouldActivateAndPersistEndpoint()
    {
        var endpoint = CreateEndpoint();
        endpoint.Deactivate();

        var endpointRepository = new FakeEndpointRepository();
        await endpointRepository.AddAsync(endpoint);

        var unitOfWork = new FakeUnitOfWork();

        var handler = new ActivateEndpointHandler(
            endpointRepository,
            unitOfWork);

        var result = await handler.HandleAsync(
            new ActivateEndpointCommand(
                TenantGuid,
                endpoint.Id.Value));

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        Assert.True(result.Value.IsActive);
        Assert.True(endpoint.IsActive);
        Assert.Equal(1, unitOfWork.SaveChangesCount);
    }

    [Fact]
    public async Task ActivateEndpoint_ShouldReturnNotFound_WhenEndpointDoesNotExist()
    {
        var endpointRepository = new FakeEndpointRepository();
        var unitOfWork = new FakeUnitOfWork();

        var handler = new ActivateEndpointHandler(
            endpointRepository,
            unitOfWork);

        var result = await handler.HandleAsync(
            new ActivateEndpointCommand(
                TenantGuid,
                EndpointGuid));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.EndpointNotFound, result.Error!.Code);
        Assert.Equal(0, unitOfWork.SaveChangesCount);
    }

    [Fact]
    public async Task ActivateEndpoint_ShouldReturnValidationError_WhenIdsAreEmpty()
    {
        var endpointRepository = new FakeEndpointRepository();
        var unitOfWork = new FakeUnitOfWork();

        var handler = new ActivateEndpointHandler(
            endpointRepository,
            unitOfWork);

        var result = await handler.HandleAsync(
            new ActivateEndpointCommand(
                Guid.Empty,
                EndpointGuid));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.Validation, result.Error!.Code);
        Assert.Equal(0, unitOfWork.SaveChangesCount);
    }

    // DeactivateEndpoint

    [Fact]
    public async Task DeactivateEndpoint_ShouldDeactivateAndPersistEndpoint()
    {
        var endpoint = CreateEndpoint();

        var endpointRepository = new FakeEndpointRepository();
        await endpointRepository.AddAsync(endpoint);

        var unitOfWork = new FakeUnitOfWork();

        var handler = new DeactivateEndpointHandler(
            endpointRepository,
            unitOfWork);

        var result = await handler.HandleAsync(
            new DeactivateEndpointCommand(
                TenantGuid,
                endpoint.Id.Value));

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        Assert.False(result.Value.IsActive);
        Assert.False(endpoint.IsActive);
        Assert.Equal(1, unitOfWork.SaveChangesCount);
    }

    [Fact]
    public async Task DeactivateEndpoint_ShouldReturnNotFound_WhenEndpointDoesNotExist()
    {
        var endpointRepository = new FakeEndpointRepository();
        var unitOfWork = new FakeUnitOfWork();

        var handler = new DeactivateEndpointHandler(
            endpointRepository,
            unitOfWork);

        var result = await handler.HandleAsync(
            new DeactivateEndpointCommand(
                TenantGuid,
                EndpointGuid));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.EndpointNotFound, result.Error!.Code);
        Assert.Equal(0, unitOfWork.SaveChangesCount);
    }

    [Fact]
    public async Task DeactivateEndpoint_ShouldReturnValidationError_WhenIdsAreEmpty()
    {
        var endpointRepository = new FakeEndpointRepository();
        var unitOfWork = new FakeUnitOfWork();

        var handler = new DeactivateEndpointHandler(
            endpointRepository,
            unitOfWork);

        var result = await handler.HandleAsync(
            new DeactivateEndpointCommand(
                TenantGuid,
                Guid.Empty));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.Validation, result.Error!.Code);
        Assert.Equal(0, unitOfWork.SaveChangesCount);
    }

    // GetEndpoint

    [Fact]
    public async Task GetEndpoint_ShouldReturnEndpoint_WhenItExists()
    {
        var endpoint = CreateEndpoint();

        var endpointRepository = new FakeEndpointRepository();
        await endpointRepository.AddAsync(endpoint);

        var handler = new GetEndpointHandler(endpointRepository);

        var result = await handler.HandleAsync(
            new GetEndpointQuery(
                TenantGuid,
                endpoint.Id.Value));

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);

        Assert.Equal(endpoint.Id.Value, result.Value.Id);
        Assert.Equal(TenantGuid, result.Value.TenantId);
        Assert.Equal(ValidUrl, result.Value.Url);
        Assert.True(result.Value.IsActive);
        Assert.Equal(FixedUtcNow, result.Value.CreatedAt);
    }

    [Fact]
    public async Task GetEndpoint_ShouldReturnNotFound_WhenEndpointDoesNotExist()
    {
        var endpointRepository = new FakeEndpointRepository();
        var handler = new GetEndpointHandler(endpointRepository);

        var result = await handler.HandleAsync(
            new GetEndpointQuery(
                TenantGuid,
                EndpointGuid));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.EndpointNotFound, result.Error!.Code);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task GetEndpoint_ShouldReturnValidationError_WhenIdsAreEmpty(
        bool emptyTenantId,
        bool emptyEndpointId)
    {
        var endpointRepository = new FakeEndpointRepository();
        var handler = new GetEndpointHandler(endpointRepository);

        var result = await handler.HandleAsync(
            new GetEndpointQuery(
                emptyTenantId ? Guid.Empty : TenantGuid,
                emptyEndpointId ? Guid.Empty : EndpointGuid));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.Validation, result.Error!.Code);
    }

    [Fact]
    public async Task GetEndpoint_ShouldNotReturnEndpointOfAnotherTenant()
    {
        var endpoint = CreateEndpoint(OtherTenantGuid);

        var endpointRepository = new FakeEndpointRepository();
        await endpointRepository.AddAsync(endpoint);

        var handler = new GetEndpointHandler(endpointRepository);

        var result = await handler.HandleAsync(
            new GetEndpointQuery(
                TenantGuid,
                EndpointGuid));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.EndpointNotFound, result.Error!.Code);
    }

    // DeleteEndpoint

    [Fact]
    public async Task DeleteEndpoint_ShouldSoftDeleteAndPersistEndpoint()
    {
        var endpoint = CreateEndpoint();

        var endpointRepository = new FakeEndpointRepository();
        await endpointRepository.AddAsync(endpoint);

        var unitOfWork = new FakeUnitOfWork();

        var handler = new DeleteEndpointHandler(
            endpointRepository,
            unitOfWork);

        var result = await handler.HandleAsync(
            new DeleteEndpointCommand(
                TenantGuid,
                endpoint.Id.Value));

        Assert.True(result.IsSuccess);
        Assert.True(result.Value);

        Assert.False(endpoint.IsActive);
        Assert.True(endpoint.IsDeleted);

        Assert.Equal(1, unitOfWork.SaveChangesCount);
    }

    [Fact]
    public async Task DeleteEndpoint_ShouldReturnNotFound_WhenEndpointDoesNotExist()
    {
        var endpointRepository = new FakeEndpointRepository();
        var unitOfWork = new FakeUnitOfWork();

        var handler = new DeleteEndpointHandler(
            endpointRepository,
            unitOfWork);

        var result = await handler.HandleAsync(
            new DeleteEndpointCommand(
                TenantGuid,
                EndpointGuid));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.EndpointNotFound, result.Error!.Code);
        Assert.Equal(0, unitOfWork.SaveChangesCount);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task DeleteEndpoint_ShouldReturnValidationError_WhenIdsAreEmpty(
        bool emptyTenantId,
        bool emptyEndpointId)
    {
        var endpointRepository = new FakeEndpointRepository();
        var unitOfWork = new FakeUnitOfWork();

        var handler = new DeleteEndpointHandler(
            endpointRepository,
            unitOfWork);

        var result = await handler.HandleAsync(
            new DeleteEndpointCommand(
                emptyTenantId ? Guid.Empty : TenantGuid,
                emptyEndpointId ? Guid.Empty : EndpointGuid));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.Validation, result.Error!.Code);
        Assert.Equal(0, unitOfWork.SaveChangesCount);
    }

    [Fact]
    public async Task DeleteEndpoint_ShouldNotDeleteEndpointOfAnotherTenant()
    {
        var endpoint = CreateEndpoint(OtherTenantGuid);

        var endpointRepository = new FakeEndpointRepository();
        await endpointRepository.AddAsync(endpoint);

        var unitOfWork = new FakeUnitOfWork();

        var handler = new DeleteEndpointHandler(
            endpointRepository,
            unitOfWork);

        var result = await handler.HandleAsync(
            new DeleteEndpointCommand(
                TenantGuid,
                endpoint.Id.Value));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.EndpointNotFound, result.Error!.Code);

        Assert.False(endpoint.IsDeleted);
        Assert.True(endpoint.IsActive);
        Assert.Equal(0, unitOfWork.SaveChangesCount);
    }

    [Fact]
    public async Task DeleteEndpoint_ShouldMakeEndpointUnavailableForSubsequentRequests()
    {
        var endpoint = CreateEndpoint();

        var endpointRepository = new FakeEndpointRepository();
        await endpointRepository.AddAsync(endpoint);

        var unitOfWork = new FakeUnitOfWork();

        var deleteHandler = new DeleteEndpointHandler(
            endpointRepository,
            unitOfWork);

        var deleteResult = await deleteHandler.HandleAsync(
            new DeleteEndpointCommand(
                TenantGuid,
                endpoint.Id.Value));

        Assert.True(deleteResult.IsSuccess);

        var getHandler = new GetEndpointHandler(endpointRepository);

        var getResult = await getHandler.HandleAsync(
            new GetEndpointQuery(
                TenantGuid,
                endpoint.Id.Value));

        Assert.False(getResult.IsSuccess);
        Assert.Equal(ErrorCodes.EndpointNotFound, getResult.Error!.Code);
    }

    // ListEndpoints

    [Fact]
    public async Task ListEndpoints_ShouldReturnEmptyList_WhenTenantHasNoEndpoints()
    {
        var endpointRepository = new FakeEndpointRepository();

        var handler = new ListEndpointsHandler(endpointRepository);

        var result = await handler.HandleAsync(
            new ListEndpointsQuery(TenantGuid));

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        Assert.Empty(result.Value);
    }

    [Fact]
    public async Task ListEndpoints_ShouldReturnEndpointsOfTenant()
    {
        var firstEndpoint = Endpoint.Create(
            TenantId.From(TenantGuid),
            WebhookUrl.Create(ValidUrl),
            FixedUtcNow);

        var secondEndpoint = Endpoint.Create(
            TenantId.From(TenantGuid),
            WebhookUrl.Create(UpdatedUrl),
            FixedUtcNow.AddMinutes(1));

        var otherTenantEndpoint = Endpoint.Create(
            TenantId.From(OtherTenantGuid),
            WebhookUrl.Create(ValidUrl),
            FixedUtcNow);

        var endpointRepository = new FakeEndpointRepository();

        await endpointRepository.AddAsync(firstEndpoint);
        await endpointRepository.AddAsync(secondEndpoint);
        await endpointRepository.AddAsync(otherTenantEndpoint);

        var handler = new ListEndpointsHandler(endpointRepository);

        var result = await handler.HandleAsync(
            new ListEndpointsQuery(TenantGuid));

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);

        Assert.Equal(2, result.Value.Count);

        Assert.Contains(
            result.Value,
            endpoint => endpoint.Id == firstEndpoint.Id.Value);

        Assert.Contains(
            result.Value,
            endpoint => endpoint.Id == secondEndpoint.Id.Value);

        Assert.DoesNotContain(
            result.Value,
            endpoint => endpoint.TenantId == OtherTenantGuid);
    }

    [Fact]
    public async Task ListEndpoints_ShouldExcludeDeletedEndpoints()
    {
        var activeEndpoint = CreateEndpoint();

        var deletedEndpoint = Endpoint.Create(
            TenantId.From(TenantGuid),
            WebhookUrl.Create(UpdatedUrl),
            FixedUtcNow);

        deletedEndpoint.Delete();

        var endpointRepository = new FakeEndpointRepository();

        await endpointRepository.AddAsync(activeEndpoint);
        await endpointRepository.AddAsync(deletedEndpoint);

        var handler = new ListEndpointsHandler(endpointRepository);

        var result = await handler.HandleAsync(
            new ListEndpointsQuery(TenantGuid));

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);

        var endpointDto = Assert.Single(result.Value);

        Assert.Equal(activeEndpoint.Id.Value, endpointDto.Id);
        Assert.DoesNotContain(
            result.Value,
            endpoint => endpoint.Id == deletedEndpoint.Id.Value);
    }

    [Fact]
    public async Task ListEndpoints_ShouldReturnValidationError_WhenTenantIdIsEmpty()
    {
        var endpointRepository = new FakeEndpointRepository();

        var handler = new ListEndpointsHandler(endpointRepository);

        var result = await handler.HandleAsync(
            new ListEndpointsQuery(Guid.Empty));

        Assert.False(result.IsSuccess);
        Assert.Equal(ErrorCodes.Validation, result.Error!.Code);
    }

    // Test helpers

    private static Endpoint CreateEndpoint(
        Guid tenantGuid = default,
        Guid endpointGuid = default)
    {
        if (tenantGuid == Guid.Empty)
            tenantGuid = TenantGuid;

        if (endpointGuid == Guid.Empty)
            endpointGuid = EndpointGuid;

        return Endpoint.Create(
            TenantId.From(tenantGuid),
            WebhookUrl.Create(ValidUrl),
            FixedUtcNow);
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

    private sealed class FakeEndpointRepository : IEndpointRepository
    {
        public List<Endpoint> Endpoints { get; } = [];

        public Task<Endpoint?> GetByIdAsync(
            TenantId tenantId,
            EndpointId endpointId,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            return Task.FromResult(
                Endpoints.SingleOrDefault(endpoint =>
                    endpoint.TenantId == tenantId &&
                    endpoint.Id == endpointId &&
                    !endpoint.IsDeleted));
        }

        public Task<IReadOnlyList<Endpoint>> ListAsync(
            TenantId tenantId,
            CancellationToken cancellationToken = default,
            int offset = 0, int? limit = null)
        {
            cancellationToken.ThrowIfCancellationRequested();

            IReadOnlyList<Endpoint> endpoints = Endpoints
                .Where(endpoint =>
                    endpoint.TenantId == tenantId &&
                    !endpoint.IsDeleted)
                .OrderByDescending(endpoint => endpoint.CreatedAt)
                .ThenByDescending(endpoint => endpoint.Id.Value)
                .Skip(offset)
                .Take(limit ?? int.MaxValue)
                .ToList();

            return Task.FromResult(endpoints);
        }

        public Task AddAsync(
            Endpoint endpoint,
            CancellationToken cancellationToken = default)
        {
            cancellationToken.ThrowIfCancellationRequested();

            Endpoints.Add(endpoint);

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
