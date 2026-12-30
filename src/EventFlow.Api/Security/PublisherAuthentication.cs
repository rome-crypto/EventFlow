using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace EventFlow.Api.Security;

internal sealed class PublisherAuthentication(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    PublisherKeys keys) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Bearer";
    public const string TenantClaim = "tenant_id";
    public const string KeyIdClaim = "api_key_id";
    public const string ScopeClaim = "scope";
    public const string PublishScope = "events:publish";
    public const string ReadDeliveriesScope = "deliveries:read";
    public const string ReplayDeliveriesScope = "deliveries:replay";
    public const string ReadEventsScope = "events:read";
    public const string ManageEndpointsScope = "endpoints:manage";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var values = Request.Headers.Authorization;
        if (values.Count == 0)
            return Task.FromResult(AuthenticateResult.NoResult());

        if (!Request.IsHttps || values.Count != 1 ||
            !AuthenticationHeaderValue.TryParse(values[0], out var authorization) ||
            !string.Equals(authorization.Scheme, SchemeName, StringComparison.OrdinalIgnoreCase) ||
            authorization.Parameter is not { } token ||
            keys.Authenticate(token) is not { } key)
        {
            return Task.FromResult(AuthenticateResult.Fail("Invalid API key."));
        }

        var identity = new ClaimsIdentity(
            [new Claim(TenantClaim, key.TenantId.ToString()), new Claim(KeyIdClaim, key.Id)], SchemeName);
        if (key.CanPublish)
            identity.AddClaim(new Claim(ScopeClaim, PublishScope));
        if (key.CanReadDeliveries)
            identity.AddClaim(new Claim(ScopeClaim, ReadDeliveriesScope));
        if (key.CanReplayDeliveries)
            identity.AddClaim(new Claim(ScopeClaim, ReplayDeliveriesScope));
        if (key.CanReadEvents)
            identity.AddClaim(new Claim(ScopeClaim, ReadEventsScope));
        if (key.CanManageEndpoints)
            identity.AddClaim(new Claim(ScopeClaim, ManageEndpointsScope));

        return Task.FromResult(AuthenticateResult.Success(
            new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName)));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.Headers.WWWAuthenticate = SchemeName;
        return base.HandleChallengeAsync(properties);
    }
}
