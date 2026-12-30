using EventFlow.Application.Abstractions.Persistence;
using EventFlow.Application.Common;
using EventFlow.Domain.Entities;
using EventFlow.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace EventFlow.Application.Features.Endpoints.Commands.RegisterEndpoint;

public sealed class RegisterEndpointHandler(
    ITenantRepository tenantRepository,
    IEndpointRepository endpointRepository,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider,
    ILogger<RegisterEndpointHandler>? logger = null)
{
    public async Task<ApplicationResult<EndpointDto>> HandleAsync(
        RegisterEndpointCommand command,
        CancellationToken cancellationToken = default)
    {
        if (command.TenantId == Guid.Empty)
        {
            return ApplicationResult<EndpointDto>.Failure(
                ErrorCodes.Validation,
                "TenantId cannot be empty.");
        }

        WebhookUrl url;

        try
        {
            url = WebhookUrl.Create(command.Url);
        }
        catch (ArgumentException exception)
        {
            return ApplicationResult<EndpointDto>.Failure(
                ErrorCodes.Validation,
                exception.Message);
        }

        var tenantId = TenantId.From(command.TenantId);

        var tenant = await tenantRepository.GetByIdAsync(
            tenantId,
            cancellationToken);

        if (tenant is null)
        {
            return ApplicationResult<EndpointDto>.Failure(
                ErrorCodes.TenantNotFound,
                "Tenant was not found.");
        }

        var endpoint = Endpoint.Create(
            tenantId,
            url,
            timeProvider.GetUtcNow());

        await endpointRepository.AddAsync(
            endpoint,
            cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        logger?.LogInformation("Registered endpoint {EndpointId} for tenant {TenantId}",
            endpoint.Id.Value, endpoint.TenantId.Value);

        return ApplicationResult<EndpointDto>.Success(
            new EndpointDto(
                endpoint.Id.Value,
                endpoint.TenantId.Value,
                endpoint.Url.Value,
                endpoint.IsActive,
                endpoint.CreatedAt));
    }
}
