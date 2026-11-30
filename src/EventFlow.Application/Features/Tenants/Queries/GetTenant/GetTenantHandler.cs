using EventFlow.Application.Abstractions.Persistence;
using EventFlow.Application.Common;
using EventFlow.Domain.ValueObjects;

namespace EventFlow.Application.Features.Tenants.Queries.GetTenant;

public sealed class GetTenantHandler(
    ITenantRepository tenantRepository)
{
    public async Task<ApplicationResult<TenantDto>> HandleAsync(
        GetTenantQuery query,
        CancellationToken cancellationToken = default)
    {
        if (query.TenantId == Guid.Empty)
        {
            return ApplicationResult<TenantDto>.Failure(
                ErrorCodes.Validation,
                "TenantId cannot be empty.");
        }

        var tenant = await tenantRepository.GetByIdAsync(
            TenantId.From(query.TenantId),
            cancellationToken);

        if (tenant is null)
        {
            return ApplicationResult<TenantDto>.Failure(
                ErrorCodes.TenantNotFound,
                "Tenant was not found.");
        }

        return ApplicationResult<TenantDto>.Success(
            new TenantDto(
                tenant.Id.Value,
                tenant.Name,
                tenant.CreatedAt));
    }
}
