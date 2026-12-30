using System.Security.Claims;
using System.Text.Json;
using System.Text.Json.Serialization;
using EventFlow.Api.Security;
using EventFlow.Application.Common;
using EventFlow.Application.Features.Endpoints.Commands.DeleteEndpoint;
using EventFlow.Application.Features.Endpoints.Commands.RegisterEndpoint;
using EventFlow.Application.Features.Endpoints.Commands.UpdateEndpoint;
using EventFlow.Application.Features.Endpoints.Queries.GetEndpoint;
using EventFlow.Application.Features.Endpoints.Queries.ListEndpoints;
using EventFlow.Application.Features.Events.Queries.GetEvent;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;

namespace EventFlow.Api;

internal static class TenantResourceEndpoints
{
    public static void MapTenantResources(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/v1/events/{id:guid}", GetEventAsync)
            .RequireAuthorization(PublisherAuthentication.ReadEventsScope)
            .AddEndpointFilter(NoStore);

        var management = endpoints.MapGroup("/api/v1/endpoints")
            .RequireAuthorization(PublisherAuthentication.ManageEndpointsScope)
            .AddEndpointFilter(NoStore);
        management.MapPost("", RegisterAsync);
        management.MapGet("", ListAsync);
        management.MapGet("/{id:guid}", GetEndpointAsync);
        management.MapPut("/{id:guid}", UpdateAsync);
        management.MapDelete("/{id:guid}", DeleteAsync);
    }

    private static async Task<Results<Ok<EventResponse>, ProblemHttpResult>> GetEventAsync(
        Guid id, ClaimsPrincipal principal, GetEventHandler handler, CancellationToken token)
    {
        var result = await handler.HandleAsync(new GetEventQuery(TenantId(principal), id), token);
        if (!result.IsSuccess)
            return Error(result.Error!);

        var @event = result.Value!;
        return TypedResults.Ok(new EventResponse(@event.Id, @event.TenantId, @event.EventType,
            JsonSerializer.Deserialize<JsonElement>(@event.Payload), @event.OccurredAt, @event.CreatedAt));
    }

    [RequestSizeLimit(16 * 1024)]
    private static async Task<Results<Created<EndpointDto>, ProblemHttpResult>> RegisterAsync(
        ReceiverRequest request, ClaimsPrincipal principal, RegisterEndpointHandler handler, CancellationToken token)
    {
        if (!TryGetHttpsUrl(request.Url, out var url))
            return InvalidUrl();

        var result = await handler.HandleAsync(new RegisterEndpointCommand(TenantId(principal), url!.AbsoluteUri), token);
        return result.IsSuccess
            ? TypedResults.Created($"/api/v1/endpoints/{result.Value!.Id}", result.Value)
            : Error(result.Error!);
    }

    private static async Task<Results<Ok<IReadOnlyList<EndpointDto>>, ProblemHttpResult>> ListAsync(
        ClaimsPrincipal principal, ListEndpointsHandler handler, CancellationToken token, int offset = 0, int limit = 50) =>
        ReadResult(await handler.HandleAsync(new ListEndpointsQuery(TenantId(principal), offset, limit), token));

    private static async Task<Results<Ok<EndpointDto>, ProblemHttpResult>> GetEndpointAsync(
        Guid id, ClaimsPrincipal principal, GetEndpointHandler handler, CancellationToken token) =>
        ReadResult(await handler.HandleAsync(new GetEndpointQuery(TenantId(principal), id), token));

    [RequestSizeLimit(16 * 1024)]
    private static async Task<Results<Ok<EndpointDto>, ProblemHttpResult>> UpdateAsync(
        Guid id, ReceiverRequest request, ClaimsPrincipal principal, UpdateEndpointHandler handler, CancellationToken token)
    {
        if (!TryGetHttpsUrl(request.Url, out var url))
            return InvalidUrl();

        return ReadResult(await handler.HandleAsync(new UpdateEndpointCommand(TenantId(principal), id, url!.AbsoluteUri), token));
    }

    private static async Task<Results<NoContent, ProblemHttpResult>> DeleteAsync(
        Guid id, ClaimsPrincipal principal, DeleteEndpointHandler handler, CancellationToken token)
    {
        var result = await handler.HandleAsync(new DeleteEndpointCommand(TenantId(principal), id), token);
        return result.IsSuccess ? TypedResults.NoContent() : Error(result.Error!);
    }

    internal static bool TryGetHttpsUrl(string? value, out Uri? uri) =>
        Uri.TryCreate(value, UriKind.Absolute, out uri) && uri.Scheme == Uri.UriSchemeHttps &&
        uri.Host.Length > 0 && uri.UserInfo.Length == 0 && uri.Fragment.Length == 0;

    private static ValueTask<object?> NoStore(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        context.HttpContext.Response.Headers.CacheControl = "no-store";
        return next(context);
    }

    private static Guid TenantId(ClaimsPrincipal principal) =>
        Guid.Parse(principal.FindFirstValue(PublisherAuthentication.TenantClaim)!);

    private static Results<Ok<T>, ProblemHttpResult> ReadResult<T>(ApplicationResult<T> result) =>
        result.IsSuccess ? TypedResults.Ok(result.Value!) : Error(result.Error!);

    private static ProblemHttpResult Error(ApplicationError error) => error.Code switch
    {
        ErrorCodes.TenantNotFound => TypedResults.Problem(statusCode: StatusCodes.Status403Forbidden),
        ErrorCodes.EventNotFound or ErrorCodes.EndpointNotFound => TypedResults.Problem(statusCode: StatusCodes.Status404NotFound),
        _ => TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, detail: error.Message)
    };

    private static ProblemHttpResult InvalidUrl() => TypedResults.Problem(
        statusCode: StatusCodes.Status400BadRequest, detail: "Enter an HTTPS URL without user info or fragments.");

    [JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
    internal sealed record ReceiverRequest
    {
        public required string Url { get; init; }
    }

    internal sealed record EventResponse(Guid Id, Guid TenantId, string EventType, JsonElement Payload,
        DateTimeOffset OccurredAt, DateTimeOffset CreatedAt);
}
