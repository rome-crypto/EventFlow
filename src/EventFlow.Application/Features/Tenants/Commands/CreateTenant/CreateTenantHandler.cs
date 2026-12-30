using EventFlow.Application.Abstractions.Persistence;
using EventFlow.Application.Common;
using EventFlow.Domain.Entities;
using Microsoft.Extensions.Logging;

namespace EventFlow.Application.Features.Tenants.Commands.CreateTenant;

public sealed class CreateTenantHandler(
    ITenantRepository tenantRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ILogger<CreateTenantHandler>? logger = null)
{
    public async Task<ApplicationResult<TenantDto>> HandleAsync(
        CreateTenantCommand command,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(command.Name))
        {
            return ApplicationResult<TenantDto>.Failure(
                ErrorCodes.Validation,
                "Tenant name cannot be empty.");
        }

        if (command.Name.Trim().Length > 200)
        {
            return ApplicationResult<TenantDto>.Failure(
                ErrorCodes.Validation,
                "Tenant name cannot exceed 200 characters.");
        }

        var tenant = Tenant.Create(
            command.Name,
            timeProvider.GetUtcNow());

        await tenantRepository.AddAsync(
            tenant,
            cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        logger?.LogInformation("Created tenant {TenantId}", tenant.Id.Value);

        return ApplicationResult<TenantDto>.Success(
            new TenantDto(
                tenant.Id.Value,
                tenant.Name,
                tenant.CreatedAt));
    }
}
