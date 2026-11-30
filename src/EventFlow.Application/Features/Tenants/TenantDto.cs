using EventFlow.Domain.Entities;
using EventFlow.Domain.ValueObjects;

namespace EventFlow.Application.Features.Tenants;

public sealed record TenantDto(
    Guid Id,
    string Name,
    DateTimeOffset CreatedAt)
{
    public static TenantDto FromEntity(Tenant tenant)
    {
        ArgumentNullException.ThrowIfNull(tenant);

        return new TenantDto(
            tenant.Id.Value,
            tenant.Name,
            tenant.CreatedAt);
    }
}
