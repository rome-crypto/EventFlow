using EventFlow.Application.Abstractions.Persistence;
using EventFlow.Application.Common;
using EventFlow.Domain.ValueObjects;

namespace EventFlow.Application.Features.Endpoints.Queries.ListEndpoints;

public sealed class ListEndpointsHandler(
    IEndpointRepository endpointRepository)
{
    public async Task<ApplicationResult<IReadOnlyList<EndpointDto>>> HandleAsync(
        ListEndpointsQuery query,
        CancellationToken cancellationToken = default)
    {
        if (query.TenantId == Guid.Empty)
        {
            return ApplicationResult<IReadOnlyList<EndpointDto>>.Failure(
                ErrorCodes.Validation,
                "TenantId cannot be empty.");
        }
        if (query.Offset < 0 || query.Limit is < 1 or > 100)
        {
            return ApplicationResult<IReadOnlyList<EndpointDto>>.Failure(
                ErrorCodes.Validation, "Offset must be non-negative and limit must be between 1 and 100.");
        }

        var endpoints = await endpointRepository.ListAsync(
            TenantId.From(query.TenantId),
            cancellationToken, query.Offset, query.Limit);

        var endpointDtos = endpoints
            .Select(endpoint => new EndpointDto(
                endpoint.Id.Value,
                endpoint.TenantId.Value,
                endpoint.Url.Value,
                endpoint.IsActive,
                endpoint.CreatedAt))
            .ToList();

        return ApplicationResult<IReadOnlyList<EndpointDto>>.Success(
            endpointDtos);
    }
}
