using EventFlow.Application.Abstractions.Persistence;
using EventFlow.Application.Common;
using EventFlow.Domain.ValueObjects;

namespace EventFlow.Application.Features.Endpoints.Queries.GetEndpoint;

public sealed class GetEndpointHandler(
    IEndpointRepository endpointRepository)
{
    public async Task<ApplicationResult<EndpointDto>> HandleAsync(
        GetEndpointQuery query,
        CancellationToken cancellationToken = default)
    {
        if (query.TenantId == Guid.Empty ||
            query.EndpointId == Guid.Empty)
        {
            return ApplicationResult<EndpointDto>.Failure(
                ErrorCodes.Validation,
                "TenantId and EndpointId cannot be empty.");
        }

        var endpoint = await endpointRepository.GetByIdAsync(
            TenantId.From(query.TenantId),
            EndpointId.From(query.EndpointId),
            cancellationToken);

        if (endpoint is null)
        {
            return ApplicationResult<EndpointDto>.Failure(
                ErrorCodes.EndpointNotFound,
                "Endpoint was not found.");
        }

        return ApplicationResult<EndpointDto>.Success(
            new EndpointDto(
                endpoint.Id.Value,
                endpoint.TenantId.Value,
                endpoint.Url.Value,
                endpoint.IsActive,
                endpoint.CreatedAt));
    }
}
