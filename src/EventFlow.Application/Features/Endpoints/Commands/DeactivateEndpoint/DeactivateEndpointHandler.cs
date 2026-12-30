using EventFlow.Application.Abstractions.Persistence;
using EventFlow.Application.Common;
using EventFlow.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace EventFlow.Application.Features.Endpoints.Commands.DeactivateEndpoint;

public sealed class DeactivateEndpointHandler(
    IEndpointRepository endpointRepository,
    IUnitOfWork unitOfWork,
    ILogger<DeactivateEndpointHandler>? logger = null)
{
    public async Task<ApplicationResult<EndpointDto>> HandleAsync(
        DeactivateEndpointCommand command,
        CancellationToken cancellationToken = default)
    {
        if (command.TenantId == Guid.Empty ||
            command.EndpointId == Guid.Empty)
        {
            return ApplicationResult<EndpointDto>.Failure(
                ErrorCodes.Validation,
                "TenantId and EndpointId cannot be empty.");
        }

        var endpoint = await endpointRepository.GetByIdAsync(
            TenantId.From(command.TenantId),
            EndpointId.From(command.EndpointId),
            cancellationToken);

        if (endpoint is null)
        {
            return ApplicationResult<EndpointDto>.Failure(
                ErrorCodes.EndpointNotFound,
                "Endpoint was not found.");
        }

        endpoint.Deactivate();

        await unitOfWork.SaveChangesAsync(cancellationToken);
        logger?.LogInformation("Deactivated endpoint {EndpointId} for tenant {TenantId}",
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
