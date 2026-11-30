using EventFlow.Application.Abstractions.Persistence;
using EventFlow.Application.Common;
using EventFlow.Domain.ValueObjects;

namespace EventFlow.Application.Features.Endpoints.Commands.UpdateEndpoint;

public sealed class UpdateEndpointHandler(
    IEndpointRepository endpointRepository,
    IUnitOfWork unitOfWork)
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

        // Endpoint currently has no URL mutation method.
        // This is intentionally a compile-time gap to address in Domain.
        endpoint.UpdateUrl(url);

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
