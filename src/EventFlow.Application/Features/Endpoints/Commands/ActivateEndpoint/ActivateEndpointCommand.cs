namespace EventFlow.Application.Features.Endpoints.Commands.ActivateEndpoint;

public sealed record ActivateEndpointCommand(
    Guid TenantId,
    Guid EndpointId);
