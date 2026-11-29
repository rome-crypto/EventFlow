using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace EventFlow.Infrastructure.Persistence;

public sealed class EventFlowDesignTimeDbContextFactory
    : IDesignTimeDbContextFactory<EventFlowDbContext>
{
    public EventFlowDbContext CreateDbContext(string[] args)
    {
        var connectionString =
            Environment.GetEnvironmentVariable(
                "ConnectionStrings__EventFlow");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Database connection string is missing. " +
                "Set ConnectionStrings__EventFlow before running EF Core tools.");
        }

        var optionsBuilder =
            new DbContextOptionsBuilder<EventFlowDbContext>();

        optionsBuilder.UseNpgsql(
            connectionString,
            npgsqlOptions =>
            {
                npgsqlOptions.MigrationsAssembly(
                    typeof(EventFlowDbContext).Assembly.FullName);
            });

        return new EventFlowDbContext(optionsBuilder.Options);
    }
}
