using EventFlow.Application.Abstractions.Persistence;
using EventFlow.Application.Common;
using EventFlow.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace EventFlow.Application.Features.Endpoints.Commands.UpdateEndpoint;

public sealed class UpdateEndpointHandler(
    IEndpointRepository endpointRepository,
    IUnitOfWork unitOfWork,
    ILogger<UpdateEndpointHandler>? logger = null)
{
    public async Task<ApplicationResult<EndpointDto>> HandleAsync(
        UpdateEndpointCommand command,
        CancellationToken cancellationToken = default)
    {
        if (command.TenantId == Guid.Empty ||
            command.EndpointId == Guid.Empty)
        {
            return ApplicationResult<EndpointDto>.Failure(
                ErrorCodes.Validation,
                "TenantId and EndpointId cannot be empty.");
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

        endpoint.UpdateUrl(url);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        logger?.LogInformation("Updated endpoint {EndpointId} for tenant {TenantId}",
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
