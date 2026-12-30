using EventFlow.Infrastructure.Persistence;
using EventFlow.Infrastructure.Tests.Integration.Fixtures;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EventFlow.Infrastructure.Tests.Integration.Persistence;

[Collection(PostgreSqlCollection.Name)]
public sealed class DatabaseMigrationTests(
    PostgreSqlFixture fixture)
{
    [Fact]
    public async Task Database_ShouldHaveAllMigrationsApplied()
    {
        // Arrange
        await using var context = fixture.CreateContext();

        // Act
        var appliedMigrations =
            context.Database.GetAppliedMigrations();

        var pendingMigrations =
            context.Database.GetPendingMigrations();

        // Assert
        Assert.Contains(
            "20261123081708_InitialPersistence",
            appliedMigrations);

        Assert.Empty(pendingMigrations);
    }

    [Fact]
    public async Task Database_ShouldContainAllPersistenceTables()
    {
        // Arrange
        await using var context = fixture.CreateContext();

        var expectedTables = new[]
        {
            "tenants",
            "events",
            "endpoints",
            "deliveries",
            "delivery_attempts",
            "delivery_outbox",
            "publication_keys",
            "delivery_replays"
        };

        // Act & Assert
        foreach (var table in expectedTables)
        {
            var exists = await TableExistsAsync(
                context,
                table);

            Assert.True(
                exists,
                $"Table '{table}' does not exist.");
        }
    }

    private static async Task<bool> TableExistsAsync(
        EventFlowDbContext context,
        string tableName)
    {
        var connection = context.Database.GetDbConnection();

        if (connection.State != System.Data.ConnectionState.Open)
        {
            await connection.OpenAsync();
        }

        await using var command = connection.CreateCommand();

        command.CommandText = """
            SELECT EXISTS (
                SELECT 1
                FROM information_schema.tables
                WHERE table_schema = 'public'
                  AND table_name = @tableName
            );
            """;

        var parameter = command.CreateParameter();

        parameter.ParameterName = "@tableName";
        parameter.Value = tableName;

        command.Parameters.Add(parameter);

        var result = await command.ExecuteScalarAsync();

        return result is true;
    }
}
