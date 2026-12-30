using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using EventFlow.Api.Security;
using EventFlow.Application.Common;
using EventFlow.Application.Features.Events.Commands.PublishEvent;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace EventFlow.Api;

internal static class PublishEventEndpoint
{
    [RequestSizeLimit(256 * 1024)]
    public static async Task<Results<Accepted<PublishReceipt>, ProblemHttpResult>> HandleAsync(
        PublishRequest request,
        HttpRequest httpRequest,
        ClaimsPrincipal publisher,
        PublishEventHandler handler,
        CancellationToken cancellationToken)
    {
        var tenantId = Guid.Parse(publisher.FindFirstValue(PublisherAuthentication.TenantClaim)!);
        string? key = null;
        if (httpRequest.Headers.TryGetValue("Idempotency-Key", out var keys))
        {
            if (keys.Count != 1)
                return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest,
                    detail: "Only one Idempotency-Key header is allowed.");
            key = keys[0] ?? string.Empty;
        }

        var result = await handler.HandleAsync(
            new PublishEventCommand(tenantId, request.EventType, request.Payload.GetRawText(), IdempotencyKey: key),
            cancellationToken);

        if (result.IsSuccess)
            return TypedResults.Accepted((string?)null, new PublishReceipt(result.Value!.Id));

        if (result.Error!.Code == ErrorCodes.TenantNotFound)
            return TypedResults.Problem(statusCode: StatusCodes.Status403Forbidden);

        if (result.Error.Code == ErrorCodes.IdempotencyConflict)
            return TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, detail: result.Error.Message);

        return TypedResults.Problem(
            statusCode: StatusCodes.Status400BadRequest,
            detail: result.Error.Message);
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    internal sealed record PublishRequest
    {
        public required string EventType { get; init; }
        public required JsonElement Payload { get; init; }
    }

    internal sealed record PublishReceipt(Guid Id);
}
