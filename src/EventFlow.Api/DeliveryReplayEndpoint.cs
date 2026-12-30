using System.Security.Claims;
using System.Text.Json.Serialization;
using EventFlow.Api.Security;
using EventFlow.Application.Common;
using EventFlow.Application.Features.Deliveries;
using EventFlow.Application.Features.Deliveries.Commands.ReplayDelivery;
using Microsoft.AspNetCore.Http.HttpResults;

namespace EventFlow.Api;

internal static class DeliveryReplayEndpoint
{
    public static async Task<Results<Accepted<DeliveryDto>, ProblemHttpResult>> HandleAsync(
        Guid id, ReplayRequest request, ClaimsPrincipal principal,
        ReplayDeliveryHandler handler, CancellationToken token)
    {
        var tenantId = Guid.Parse(principal.FindFirstValue(PublisherAuthentication.TenantClaim)!);
        var keyId = principal.FindFirstValue(PublisherAuthentication.KeyIdClaim)!;
        var result = await handler.HandleAsync(
            new ReplayDeliveryCommand(tenantId, id, request.ExpectedAttemptCount, keyId), token);
        if (result.IsSuccess)
            return TypedResults.Accepted((string?)null, result.Value!);

        var status = result.Error!.Code switch
        {
            ErrorCodes.DeliveryNotFound => StatusCodes.Status404NotFound,
            ErrorCodes.ReplayConflict => StatusCodes.Status409Conflict,
            _ => StatusCodes.Status400BadRequest
        };
        return TypedResults.Problem(statusCode: status, detail: result.Error.Message);
    }

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    internal sealed record ReplayRequest
    {
        public required int ExpectedAttemptCount { get; init; }
    }
}
