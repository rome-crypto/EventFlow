namespace EventFlow.Application.Features.Endpoints.Commands.RegisterEndpoint;

public sealed record RegisterEndpointCommand(
    Guid TenantId,
    string Url);
