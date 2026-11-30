namespace EventFlow.Application.Common;

public sealed record EndpointDto(
    Guid Id,
    Guid TenantId,
    string Url,
    bool IsActive,
    DateTimeOffset CreatedAt);
