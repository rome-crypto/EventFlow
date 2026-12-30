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

    public string ConnectionString => _postgres.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();

        await using var context = CreateContext();

        await context.Database.MigrateAsync();
    }

    public EventFlowDbContext CreateContext()
    {
        return new EventFlowDbContext(new DbContextOptionsBuilder<EventFlowDbContext>()
            .UseNpgsql(ConnectionString)
            .Options);
    }

    public async Task RestartAsync()
    {
        await _postgres.StopAsync();
        await _postgres.StartAsync();
    }

    public async Task DisposeAsync()
    {
        await _postgres.DisposeAsync();
    }
}
