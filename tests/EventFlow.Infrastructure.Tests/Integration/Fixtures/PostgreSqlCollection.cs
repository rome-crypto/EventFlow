using Xunit;

namespace EventFlow.Infrastructure.Tests.Integration.Fixtures;

[CollectionDefinition(Name)]
public sealed class PostgreSqlCollection
    : ICollectionFixture<PostgreSqlFixture>
{
    public const string Name = "PostgreSQL Integration Tests";
}