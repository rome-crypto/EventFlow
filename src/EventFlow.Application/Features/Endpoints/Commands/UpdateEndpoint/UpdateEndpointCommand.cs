namespace EventFlow.Application.Features.Endpoints.Commands.UpdateEndpoint;

public sealed record UpdateEndpointCommand(
    Guid TenantId,
    Guid EndpointId,
    string Url);
