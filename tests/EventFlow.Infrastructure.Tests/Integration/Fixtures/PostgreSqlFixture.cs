using EventFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;
using Xunit;

namespace EventFlow.Infrastructure.Tests.Integration.Fixtures;

public sealed class PostgreSqlFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _postgres =
        new PostgreSqlBuilder("postgres:17-alpine")
            .WithDatabase("eventflow_tests")
            .WithUsername("test")
            .WithPassword("test")
            .Build();

    private DbContextOptions<EventFlowDbContext> _options = null!;

    public string ConnectionString => _postgres.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        _options = new DbContextOptionsBuilder<EventFlowDbContext>()
            .UseNpgsql(ConnectionString)
            .Options;

        await using var context = CreateContext();

        await context.Database.MigrateAsync();
    }

    public EventFlowDbContext CreateContext()
    {
        return new EventFlowDbContext(_options);
    }

    public async Task DisposeAsync()
    {
        await _postgres.DisposeAsync();
    }
}