namespace EventFlow.Application.Features.Endpoints.Commands.DeleteEndpoint;

public sealed record DeleteEndpointCommand(
    Guid TenantId,
    Guid EndpointId);