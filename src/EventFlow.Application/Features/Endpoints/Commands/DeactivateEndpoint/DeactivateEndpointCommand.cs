namespace EventFlow.Application.Features.Endpoints.Commands.DeactivateEndpoint;

public sealed record DeactivateEndpointCommand(
    Guid TenantId,
    Guid EndpointId);
