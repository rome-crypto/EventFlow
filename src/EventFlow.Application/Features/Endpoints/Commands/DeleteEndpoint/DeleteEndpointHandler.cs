using EventFlow.Application.Abstractions.Persistence;
using EventFlow.Application.Common;
using EventFlow.Domain.ValueObjects;

namespace EventFlow.Application.Features.Endpoints.Commands.DeleteEndpoint;

public sealed class DeleteEndpointHandler(
    IEndpointRepository endpointRepository,
    IUnitOfWork unitOfWork)
{
    public async Task<ApplicationResult<bool>> HandleAsync(
        DeleteEndpointCommand command,
        CancellationToken cancellationToken = default)
    {
        if (command.TenantId == Guid.Empty ||
            command.EndpointId == Guid.Empty)
        {
            return ApplicationResult<bool>.Failure(
                ErrorCodes.Validation,
                "TenantId and EndpointId cannot be empty.");
        }

        var endpoint = await endpointRepository.GetByIdAsync(
            TenantId.From(command.TenantId),
            EndpointId.From(command.EndpointId),
            cancellationToken);

        if (endpoint is null)
        {
            return ApplicationResult<bool>.Failure(
                ErrorCodes.EndpointNotFound,
                "Endpoint was not found.");
        }

        endpoint.Delete();

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return ApplicationResult<bool>.Success(true);
    }
}