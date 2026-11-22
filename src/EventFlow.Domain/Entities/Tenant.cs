using EventFlow.Domain.Common;
using EventFlow.Domain.ValueObjects;

namespace EventFlow.Domain.Entities;

public sealed class Tenant : AggregateRoot<TenantId>
{
    private Tenant() { }

    public string Name { get; private set; } = null!;

    public DateTimeOffset CreatedAt { get; private set; }

    private Tenant(
        TenantId id,
        string name,
        DateTimeOffset createdAt)
        : base(id)
    {
        Name = name;
        CreatedAt = createdAt.ToUniversalTime();
    }

    public static Tenant Create(
        string name,
        DateTimeOffset createdAt)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException(
                "Tenant name cannot be empty.",
                nameof(name));

        var normalizedName = name.Trim();

        if (normalizedName.Length > 200)
            throw new ArgumentException(
                "Tenant name cannot exceed 200 characters.",
                nameof(name));

        return new Tenant(
            TenantId.New(),
            normalizedName,
            createdAt);
    }

    public void Rename(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException(
                "Tenant name cannot be empty.",
                nameof(name));

        var normalizedName = name.Trim();

        if (normalizedName.Length > 200)
            throw new ArgumentException(
                "Tenant name cannot exceed 200 characters.",
                nameof(name));

        Name = normalizedName;
    }
}