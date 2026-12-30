using System.Text.Json;
using EventFlow.Application.Features.Endpoints.Commands.RegisterEndpoint;
using EventFlow.Domain.ValueObjects;
using EventFlow.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using EventId = EventFlow.Domain.ValueObjects.EventId;

namespace EventFlow.Api;

internal static class OperatorCommands
{
    public static bool IsCommand(string? name) =>
        name is "register-receiver" or "inspect-event" ||
        name?.StartsWith("provision-", StringComparison.Ordinal) == true;

    public static async Task<int> RunAsync(IServiceProvider services, string[] args)
    {
        if (args is ["provision-publisher", var name])
            return await ProvisionApiKey.CreatePublisherAsync(services, name);

        if (args is [var provision, var ownerTenant] && TryId(ownerTenant, out var ownerTenantId))
        {
            var permission = provision switch
            {
                "provision-publisher-key" => "CanPublish",
                "provision-delivery-reader" => "CanReadDeliveries",
                "provision-delivery-replayer" => "CanReplayDeliveries",
                "provision-event-reader" => "CanReadEvents",
                "provision-endpoint-manager" => "CanManageEndpoints",
                _ => null
            };
            if (permission is not null)
                return await ProvisionApiKey.CreateForTenantAsync(services, ownerTenantId, permission);
        }

        if (args is ["register-receiver", var tenant, var url] && TryId(tenant, out var tenantId) &&
            TenantResourceEndpoints.TryGetHttpsUrl(url, out var receiver))
        {
            await using var scope = services.CreateAsyncScope();
            var handler = scope.ServiceProvider.GetRequiredService<RegisterEndpointHandler>();
            var result = await handler.HandleAsync(new RegisterEndpointCommand(tenantId, receiver!.AbsoluteUri));
            if (!result.IsSuccess)
            {
                Console.Error.WriteLine(result.Error!.Message);
                return 2;
            }

            Console.WriteLine($"EndpointId={result.Value!.Id}");
            return 0;
        }

        if (args is ["inspect-event", var owner, var eventId] && TryId(owner, out var ownerId) &&
            TryId(eventId, out var id))
        {
            await using var scope = services.CreateAsyncScope();
            return await InspectEventAsync(scope.ServiceProvider.GetRequiredService<EventFlowDbContext>(),
                TenantId.From(ownerId), EventId.From(id));
        }

        Console.Error.WriteLine("""
            Usage: provision-publisher <tenant-name>
                   provision-publisher-key <tenant-id>
                   provision-delivery-reader <tenant-id>
                   provision-delivery-replayer <tenant-id>
                   provision-event-reader <tenant-id>
                   provision-endpoint-manager <tenant-id>
                   register-receiver <tenant-id> <https-url>
                   inspect-event <tenant-id> <event-id>
            """);
        return 2;
    }

    private static bool TryId(string value, out Guid id) =>
        Guid.TryParse(value, out id) && id != Guid.Empty;

    private static async Task<int> InspectEventAsync(EventFlowDbContext db, TenantId tenant, EventId id)
    {
        if (!await db.Events.AnyAsync(e => e.TenantId == tenant && e.Id == id))
        {
            Console.Error.WriteLine("Event not found.");
            return 3;
        }

        var deliveries = await db.Deliveries.AsNoTracking()
            .Where(d => d.TenantId == tenant && d.EventId == id)
            .OrderBy(d => d.Id)
            .Include(d => d.Attempts)
            .Include(d => d.Replays)
            .AsSplitQuery()
            .ToListAsync();
        Console.WriteLine(JsonSerializer.Serialize(deliveries.Select(d => new
        {
            DeliveryId = d.Id.Value,
            EndpointId = d.EndpointId.Value,
            Status = d.Status.ToString(),
            d.NextAttemptAt,
            Attempts = d.Attempts.OrderBy(a => a.AttemptNumber).Select(a => new
            {
                AttemptId = a.Id.Value,
                a.AttemptNumber,
                Status = a.Status.ToString(),
                a.HttpStatusCode,
                a.StartedAt,
                a.CompletedAt
            }),
            Replays = d.Replays.OrderBy(r => r.AttemptsBeforeReplay).Select(r => new
            {
                r.AttemptsBeforeReplay,
                r.RequestedByKeyId,
                r.RequestedAt
            })
        })));
        return 0;
    }
}
