namespace EventFlow.Application.Features.Endpoints.Queries.GetEndpoint;

public sealed record GetEndpointQuery(
    Guid TenantId,
    Guid EndpointId);
