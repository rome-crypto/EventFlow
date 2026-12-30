using System.Security.Claims;
using EventFlow.Api.Security;
using EventFlow.Application.Common;
using EventFlow.Application.Features.Deliveries;
using EventFlow.Application.Features.Deliveries.Queries.GetDelivery;
using EventFlow.Application.Features.Deliveries.Queries.GetDeliveryAttempts;
using EventFlow.Application.Features.Deliveries.Queries.ListDeliveries;
using Microsoft.AspNetCore.Http.HttpResults;

namespace EventFlow.Api;

internal static class DeliveryReadEndpoints
{
    public static void MapDeliveryReads(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/v1/deliveries")
            .RequireAuthorization(PublisherAuthentication.ReadDeliveriesScope)
            .AddEndpointFilter(async (context, next) =>
            {
                context.HttpContext.Response.Headers.CacheControl = "no-store";
                return await next(context);
            });
        group.MapGet("", ListAsync);
        group.MapGet("/{id:guid}", GetAsync);
        group.MapGet("/{id:guid}/attempts", GetAttemptsAsync);
    }

    private static async Task<Results<Ok<IReadOnlyList<DeliveryDto>>, ProblemHttpResult>> ListAsync(
        ClaimsPrincipal principal, ListDeliveriesHandler handler, CancellationToken token,
        int offset = 0, int limit = 50, Guid? eventId = null, string? status = null) =>
        ReadResult(await handler.HandleAsync(new ListDeliveriesQuery(TenantId(principal), offset, limit, eventId, status), token));

    private static async Task<Results<Ok<DeliveryDto>, ProblemHttpResult>> GetAsync(
        Guid id, ClaimsPrincipal principal, GetDeliveryHandler handler, CancellationToken token) =>
        ReadResult(await handler.HandleAsync(new GetDeliveryQuery(TenantId(principal), id), token));

    private static async Task<Results<Ok<IReadOnlyList<DeliveryAttemptDto>>, ProblemHttpResult>> GetAttemptsAsync(
        Guid id, ClaimsPrincipal principal, GetDeliveryAttemptsHandler handler, CancellationToken token) =>
        ReadResult(await handler.HandleAsync(new GetDeliveryAttemptsQuery(TenantId(principal), id), token));

    private static Guid TenantId(ClaimsPrincipal principal) =>
        Guid.Parse(principal.FindFirstValue(PublisherAuthentication.TenantClaim)!);

    private static Results<Ok<T>, ProblemHttpResult> ReadResult<T>(ApplicationResult<T> result)
    {
        if (result.IsSuccess)
            return TypedResults.Ok(result.Value!);

        return result.Error!.Code switch
        {
            ErrorCodes.TenantNotFound => TypedResults.Problem(statusCode: StatusCodes.Status403Forbidden),
            ErrorCodes.DeliveryNotFound => TypedResults.Problem(statusCode: StatusCodes.Status404NotFound),
            _ => TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, detail: result.Error.Message)
        };
    }
}
