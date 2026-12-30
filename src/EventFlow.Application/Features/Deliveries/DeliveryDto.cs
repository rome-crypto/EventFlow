using EventFlow.Domain.Entities;

namespace EventFlow.Application.Features.Deliveries;

public sealed record DeliveryDto(
    Guid Id, Guid TenantId, Guid EventId, Guid EndpointId,
    string Status, int AttemptCount, DateTimeOffset CreatedAt,
    DateTimeOffset? NextAttemptAt, DateTimeOffset? CompletedAt)
{
    internal static DeliveryDto From(Delivery delivery) => new(
        delivery.Id.Value, delivery.TenantId.Value, delivery.EventId.Value, delivery.EndpointId.Value,
        delivery.Status.ToString(), delivery.AttemptCount, delivery.CreatedAt,
        delivery.NextAttemptAt, delivery.CompletedAt);
}

public sealed record DeliveryAttemptDto(
    Guid Id, Guid DeliveryId, int AttemptNumber, string Status,
    DateTimeOffset StartedAt, DateTimeOffset? CompletedAt,
    int? HttpStatusCode, TimeSpan? Duration);
