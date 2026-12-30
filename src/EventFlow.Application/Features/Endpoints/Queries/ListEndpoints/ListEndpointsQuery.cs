namespace EventFlow.Application.Features.Endpoints.Queries.ListEndpoints;

public sealed record ListEndpointsQuery(Guid TenantId, int Offset = 0, int? Limit = null);
