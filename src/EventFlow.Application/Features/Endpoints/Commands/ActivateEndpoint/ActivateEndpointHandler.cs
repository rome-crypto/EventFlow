using EventFlow.Application.Abstractions.Persistence;
using EventFlow.Application.Common;
using EventFlow.Domain.ValueObjects;

namespace EventFlow.Application.Features.Endpoints.Commands.ActivateEndpoint;

public sealed class ActivateEndpointHandler(
    IEndpointRepository endpointRepository,
    IUnitOfWork unitOfWork)
{
    public async Task<ApplicationResult<EndpointDto>> HandleAsync(
        ActivateEndpointCommand command,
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

        endpoint.Activate();

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return ApplicationResult<EndpointDto>.Success(
            new EndpointDto(
                endpoint.Id.Value,
                endpoint.TenantId.Value,
                endpoint.Url.Value,
                endpoint.IsActive,
                endpoint.CreatedAt));
    }
}
