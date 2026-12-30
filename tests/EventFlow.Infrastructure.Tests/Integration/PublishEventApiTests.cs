using System.Collections.Concurrent;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using EventFlow.Application.Common;
using EventFlow.Application.Features.Deliveries;
using EventFlow.Domain.Entities;
using EventFlow.Domain.Enums;
using EventFlow.Domain.ValueObjects;
using EventFlow.Infrastructure.Tests.Integration.Fixtures;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Npgsql;
using Endpoint = EventFlow.Domain.Entities.Endpoint;

namespace EventFlow.Infrastructure.Tests.Integration;

public sealed class PublishEventApiTests(PostgreSqlFixture database)
    : IClassFixture<PostgreSqlFixture>
{
    private const string Secret = "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA";

    [Fact]
    public async Task PublisherCommitsEventAndOnlyItsTenantsDeliveriesBeforeResponding()
    {
        var (tenant, otherTenant) = await SeedTenantsAsync();
        using var api = CreateApi(tenant.Id, canPublish: true);
        using var client = CreateClient(api);
        using var request = PublishRequest("test." + Secret);
        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        var receipt = await response.Content.ReadFromJsonAsync<Receipt>();
        await using var verify = database.CreateContext();
        var saved = Assert.Single(await verify.Events.Where(e => e.TenantId == tenant.Id).ToListAsync());
        Assert.Equal(saved.Id.Value, receipt!.Id);
        Assert.Equal("order.created", saved.EventType.Value);
        var delivery = Assert.Single(await verify.Deliveries.Where(d => d.EventId == saved.Id).ToListAsync());
        Assert.Equal(tenant.Id, delivery.TenantId);
        var message = Assert.Single(await verify.DeliveryOutbox.Where(m => m.TenantId == tenant.Id).ToListAsync());
        Assert.Equal(delivery.Id, message.DeliveryId);
        Assert.Null(message.PublishedAt);
        Assert.False(await verify.Events.AnyAsync(e => e.TenantId == otherTenant.Id));
    }

    [Theory]
    [InlineData(null, true, false, HttpStatusCode.Unauthorized)]
    [InlineData("unknown", true, false, HttpStatusCode.Unauthorized)]
    [InlineData("wrong-secret", true, false, HttpStatusCode.Unauthorized)]
    [InlineData("valid", false, false, HttpStatusCode.Forbidden)]
    [InlineData("valid", true, true, HttpStatusCode.BadRequest)]
    public async Task RejectedRequestsDoNotPersistAnEventOrDelivery(
        string? credential, bool canPublish, bool spoofTenant, HttpStatusCode status)
    {
        var (tenant, otherTenant) = await SeedTenantsAsync();
        using var api = CreateApi(tenant.Id, canPublish);
        using var client = CreateClient(api);
        var key = credential switch
        {
            "valid" => "test." + Secret,
            "unknown" => "unknown." + Secret,
            "wrong-secret" => "test.B" + Secret[1..],
            _ => null
        };
        using var request = PublishRequest(key, spoofTenant ? otherTenant.Id.Value : null);
        using var response = await client.SendAsync(request);

        Assert.Equal(status, response.StatusCode);
        await using var verify = database.CreateContext();
        Assert.False(await verify.Events.AnyAsync(e => e.TenantId == tenant.Id || e.TenantId == otherTenant.Id));
        Assert.False(await verify.Deliveries.AnyAsync(d => d.TenantId == tenant.Id || d.TenantId == otherTenant.Id));
    }

    [Fact]
    public async Task DeliveryReaderSeesOnlyItsOwnDeliveriesAndAttempts()
    {
        var (tenant, otherTenant) = await SeedTenantsAsync();
        using var ownerApi = CreateApi(tenant.Id, canPublish: true);
        using var otherApi = CreateApi(otherTenant.Id, canPublish: true);
        using var owner = CreateClient(ownerApi);
        using var other = CreateClient(otherApi);
        var older = await PublishWithKeyAsync(owner, "older");
        var newer = await PublishWithKeyAsync(owner, "newer");
        var foreign = await PublishWithKeyAsync(other, "foreign");
        Guid deliveryId, foreignDeliveryId;
        await using (var setup = database.CreateContext())
        {
            var recent = await setup.Deliveries.SingleAsync(d => d.EventId == EventId.From(newer));
            var attempt = recent.StartAttempt(DateTimeOffset.UtcNow);
            recent.MarkAttemptSucceeded(attempt.Id, DateTimeOffset.UtcNow, 204);
            await setup.SaveChangesAsync();
            deliveryId = recent.Id.Value;
            foreignDeliveryId = (await setup.Deliveries.SingleAsync(d => d.EventId == EventId.From(foreign))).Id.Value;
        }

        var (readerKey, settings) = await ProvisionKeyAsync("provision-delivery-reader", tenant.Id.Value.ToString());
        using var readerApi = CreateApi(settings);
        using var reader = CreateClient(readerApi);
        reader.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", readerKey);
        const string deliveries = "/api/v1/deliveries";

        var firstPage = await reader.GetFromJsonAsync<DeliveryDto[]>($"{deliveries}?limit=1");
        var secondPage = await reader.GetFromJsonAsync<DeliveryDto[]>($"{deliveries}?offset=1&limit=1");
        Assert.Equal(newer, Assert.Single(firstPage!).EventId);
        Assert.Equal(older, Assert.Single(secondPage!).EventId);
        var pending = await reader.GetFromJsonAsync<DeliveryDto[]>($"{deliveries}?status=Pending&limit=1");
        Assert.Equal(older, Assert.Single(pending!).EventId);
        Assert.Empty((await reader.GetFromJsonAsync<DeliveryDto[]>($"{deliveries}?eventId={foreign}"))!);
        var byEvent = await reader.GetFromJsonAsync<DeliveryDto[]>($"{deliveries}?eventId={newer}");
        Assert.Equal(newer, Assert.Single(byEvent!).EventId);
        Assert.Empty((await reader.GetFromJsonAsync<DeliveryDto[]>($"{deliveries}?offset=2"))!);
        using var receipt = await reader.GetAsync($"{deliveries}/{deliveryId}");
        Assert.Equal(HttpStatusCode.OK, receipt.StatusCode);
        Assert.True(receipt.Headers.CacheControl?.NoStore);
        var delivery = await receipt.Content.ReadFromJsonAsync<DeliveryDto>();
        Assert.Equal("Succeeded", delivery!.Status);
        var attempts = await reader.GetFromJsonAsync<DeliveryAttemptDto[]>($"{deliveries}/{deliveryId}/attempts");
        Assert.Equal(204, Assert.Single(attempts!).HttpStatusCode);

        using var hidden = await reader.GetAsync($"{deliveries}/{foreignDeliveryId}");
        using var missing = await reader.GetAsync($"{deliveries}/{Guid.NewGuid()}");
        using var hiddenAttempts = await reader.GetAsync($"{deliveries}/{foreignDeliveryId}/attempts");
        using var invalidPage = await reader.GetAsync($"{deliveries}?limit=101");
        using var invalidStatus = await reader.GetAsync($"{deliveries}?status=999");
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);
        Assert.Equal(missing.StatusCode, hidden.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, hiddenAttempts.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidPage.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, invalidStatus.StatusCode);

        using var publish = PublishRequest(readerKey);
        using var rejected = await reader.SendAsync(publish);
        Assert.Equal(HttpStatusCode.Forbidden, rejected.StatusCode);
    }

    [Fact]
    public async Task ReadinessRequiresPostgresWhileLivenessRemainsAvailable()
    {
        var responses = new ConcurrentQueue<int>();
        var unavailableMetric = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, active) =>
        {
            if (instrument.Meter.Name == "Microsoft.AspNetCore.Hosting" &&
                instrument.Name == "http.server.request.duration")
                active.EnableMeasurementEvents(instrument);
        };
        listener.SetMeasurementEventCallback<double>((_, _, tags, _) =>
        {
            string? route = null;
            int? status = null;
            foreach (var tag in tags)
            {
                if (tag.Key == "http.route")
                    route = tag.Value as string;
                if (tag.Key == "http.response.status_code")
                    status = tag.Value as int?;
            }
            if (route != "/health/ready" || status is null)
                return;
            responses.Enqueue(status.Value);
            if (status == StatusCodes.Status503ServiceUnavailable)
                unavailableMetric.TrySetResult();
        });
        listener.Start();

        var (tenant, _) = await SeedTenantsAsync();
        using var healthyApi = CreateApi(tenant.Id, canPublish: true);
        using var healthy = CreateClient(healthyApi);
        using var ready = await healthy.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.OK, ready.StatusCode);

        var unavailable = new NpgsqlConnectionStringBuilder(database.ConnectionString)
        {
            Database = $"missing_{Guid.NewGuid():N}"
        };
        using var offlineApi = CreateApi(new Dictionary<string, string?>
        {
            ["ConnectionStrings:EventFlow"] = unavailable.ConnectionString
        });
        using var offline = CreateClient(offlineApi);
        using var live = await offline.GetAsync("/health/live");
        using var notReady = await offline.GetAsync("/health/ready");
        Assert.Equal(HttpStatusCode.OK, live.StatusCode);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, notReady.StatusCode);
        Assert.DoesNotContain(unavailable.Database!, await notReady.Content.ReadAsStringAsync());
        await unavailableMetric.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Contains(200, responses);
        Assert.Contains(503, responses);
    }

    [Fact]
    public async Task OpenApiDescribesBearerOnProtectedRoutesButNotHealth()
    {
        var (tenant, _) = await SeedTenantsAsync();
        using var api = CreateApi(tenant.Id, canPublish: true);
        using var client = CreateClient(api);
        var spec = await client.GetFromJsonAsync<JsonElement>("/openapi/v1.json");
        var bearer = spec.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer");
        Assert.Equal("http", bearer.GetProperty("type").GetString());
        Assert.Equal("bearer", bearer.GetProperty("scheme").GetString());
        var paths = spec.GetProperty("paths");
        var publish = paths.GetProperty("/api/v1/events").GetProperty("post");
        var retry = paths.GetProperty("/api/v1/deliveries/{id}/retry").GetProperty("post");
        Assert.True(publish.GetProperty("security")[0].TryGetProperty("Bearer", out _));
        Assert.True(retry.GetProperty("security")[0].TryGetProperty("Bearer", out _));
        Assert.False(paths.GetProperty("/health/live").GetProperty("get").TryGetProperty("security", out _));
    }

    [Theory]
    [InlineData(false, HttpStatusCode.Unauthorized)]
    [InlineData(true, HttpStatusCode.Forbidden)]
    public async Task DeliveryReadRequiresItsOwnPermission(bool authenticate, HttpStatusCode status)
    {
        var (tenant, _) = await SeedTenantsAsync();
        using var api = CreateApi(tenant.Id, canPublish: true);
        using var client = CreateClient(api);
        if (authenticate)
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "test." + Secret);

        var deliveries = "/api/v1/deliveries";
        var item = $"{deliveries}/{Guid.NewGuid()}";
        foreach (var route in new[] { deliveries, item, $"{item}/attempts" })
        {
            using var response = await client.GetAsync(route);
            Assert.Equal(status, response.StatusCode);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            var problem = await response.Content.ReadFromJsonAsync<JsonElement>();
            Assert.Equal((int)status, problem.GetProperty("status").GetInt32());
            if (status == HttpStatusCode.Unauthorized)
                Assert.Contains(response.Headers.WwwAuthenticate, header => header.Scheme == "Bearer");
        }
    }

    [Fact]
    public async Task EventReaderCanReadOnlyEventsForItsTenant()
    {
        var (tenant, otherTenant) = await SeedTenantsAsync();
        using var ownerApi = CreateApi(tenant.Id, canPublish: true);
        using var foreignApi = CreateApi(otherTenant.Id, canPublish: true);
        using var owner = CreateClient(ownerApi);
        using var other = CreateClient(foreignApi);
        var owned = await PublishWithKeyAsync(owner, "owned-event");
        var foreign = await PublishWithKeyAsync(other, "foreign-event");

        using var noScope = await SendAsync(owner, HttpMethod.Get, $"/api/v1/events/{owned}", "test." + Secret);
        Assert.Equal(HttpStatusCode.Forbidden, noScope.StatusCode);

        var (key, settings) = await ProvisionKeyAsync("provision-event-reader", tenant.Id.Value.ToString());
        using var readerApi = CreateApi(settings);
        using var reader = CreateClient(readerApi);
        using var response = await SendAsync(reader, HttpMethod.Get, $"/api/v1/events/{owned}", key);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(123, body.GetProperty("payload").GetProperty("orderId").GetInt32());
        using var inaccessible = await SendAsync(reader, HttpMethod.Get, $"/api/v1/events/{foreign}", key);
        using var absent = await SendAsync(reader, HttpMethod.Get, $"/api/v1/events/{Guid.NewGuid()}", key);
        Assert.Equal(HttpStatusCode.NotFound, inaccessible.StatusCode);
        Assert.Equal(absent.StatusCode, inaccessible.StatusCode);
        using var unauthorizedPublish = PublishRequest(key);
        using var rejected = await reader.SendAsync(unauthorizedPublish);
        Assert.Equal(HttpStatusCode.Forbidden, rejected.StatusCode);
    }

    [Fact]
    public async Task EndpointManagerCanRegisterUpdateReadAndSoftDeleteOwnEndpoints()
    {
        var (tenant, otherTenant) = await SeedTenantsAsync();
        const string endpoints = "/api/v1/endpoints";
        const string firstUrl = "https://example.com/managed";
        const string updatedUrl = "https://example.com/updated";
        using var noScopeApi = CreateApi(tenant.Id, canPublish: true);
        using var noScope = CreateClient(noScopeApi);
        using var denied = await SendAsync(noScope, HttpMethod.Post, endpoints, "test." + Secret, new { url = firstUrl });
        Assert.Equal(HttpStatusCode.Forbidden, denied.StatusCode);

        var (key, settings) = await ProvisionKeyAsync("provision-endpoint-manager", tenant.Id.Value.ToString());
        using var api = CreateApi(settings);
        using var tenantClient = CreateClient(api);
        using var invalid = await SendAsync(tenantClient, HttpMethod.Post, endpoints, key, new { url = "http://example.com" });
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var spoof = await SendAsync(tenantClient, HttpMethod.Post, endpoints, key,
            new { url = firstUrl, tenantId = otherTenant.Id.Value });
        Assert.Equal(HttpStatusCode.BadRequest, spoof.StatusCode);

        using var created = await SendAsync(tenantClient, HttpMethod.Post, endpoints, key, new { url = firstUrl });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var endpoint = (await created.Content.ReadFromJsonAsync<EndpointDto>())!;
        Assert.Equal(tenant.Id.Value, endpoint.TenantId);
        var path = $"{endpoints}/{endpoint.Id}";
        Assert.Equal(path, created.Headers.Location!.OriginalString);

        using var firstPage = await SendAsync(tenantClient, HttpMethod.Get, $"{endpoints}?limit=1", key);
        Assert.Equal(endpoint.Id, Assert.Single((await firstPage.Content.ReadFromJsonAsync<EndpointDto[]>())!).Id);
        using var secondPage = await SendAsync(tenantClient, HttpMethod.Get, $"{endpoints}?offset=1&limit=1", key);
        Assert.Equal(tenant.Id.Value, Assert.Single((await secondPage.Content.ReadFromJsonAsync<EndpointDto[]>())!).TenantId);
        using var read = await SendAsync(tenantClient, HttpMethod.Get, path, key);
        Assert.Equal(firstUrl, (await read.Content.ReadFromJsonAsync<EndpointDto>())!.Url);

        await using var verify = database.CreateContext();
        var foreign = await verify.Endpoints.SingleAsync(e => e.TenantId == otherTenant.Id);
        using var deniedRead = await SendAsync(tenantClient, HttpMethod.Get, $"{endpoints}/{foreign.Id.Value}", key);
        using var deniedUpdate = await SendAsync(tenantClient, HttpMethod.Put, $"{endpoints}/{foreign.Id.Value}", key,
            new { url = updatedUrl });
        using var deniedDelete = await SendAsync(tenantClient, HttpMethod.Delete, $"{endpoints}/{foreign.Id.Value}", key);
        Assert.Equal(HttpStatusCode.NotFound, deniedRead.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, deniedUpdate.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, deniedDelete.StatusCode);

        using var updated = await SendAsync(tenantClient, HttpMethod.Put, path, key, new { url = updatedUrl });
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        Assert.Equal(updatedUrl, (await updated.Content.ReadFromJsonAsync<EndpointDto>())!.Url);
        using var deleted = await SendAsync(tenantClient, HttpMethod.Delete, path, key);
        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        using var gone = await SendAsync(tenantClient, HttpMethod.Get, path, key);
        Assert.Equal(HttpStatusCode.NotFound, gone.StatusCode);
        Assert.True(await verify.Endpoints.AnyAsync(e => e.Id == EndpointId.From(endpoint.Id) && e.IsDeleted));
        Assert.True(await verify.Endpoints.AnyAsync(e => e.Id == foreign.Id && !e.IsDeleted));
    }

    [Fact]
    public async Task ManualReplayRetainsIdentityAndAuditsOneConcurrentRequest()
    {
        var (tenant, otherTenant) = await SeedTenantsAsync();
        using var publisherApi = CreateApi(tenant.Id, canPublish: true);
        using var publisher = CreateClient(publisherApi);
        var eventId = EventId.From(await PublishWithKeyAsync(publisher, "replay"));
        Guid deliveryId, originalAttemptId;
        await using (var setup = database.CreateContext())
        {
            var delivery = await setup.Deliveries.SingleAsync(d => d.EventId == eventId);
            var now = DateTimeOffset.UtcNow;
            var attempt = delivery.StartAttempt(now);
            delivery.HandleFailedAttempt(attempt.Id, now,
                RetryPolicy.Create(1, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1), 1), "failed", 503);
            await setup.SaveChangesAsync();
            deliveryId = delivery.Id.Value;
            originalAttemptId = attempt.Id.Value;
        }

        var path = $"/api/v1/deliveries/{deliveryId}/retry";
        using var noPermission = await PostReplayAsync(publisher, "test." + Secret, path, 1);
        Assert.Equal(HttpStatusCode.Forbidden, noPermission.StatusCode);

        using var otherApi = CreateApi(otherTenant.Id, canPublish: false, canReplayDeliveries: true);
        using var other = CreateClient(otherApi);
        using var hidden = await PostReplayAsync(other, "test." + Secret, path, 1);
        Assert.Equal(HttpStatusCode.NotFound, hidden.StatusCode);

        var (replayKey, replaySettings) = await ProvisionKeyAsync(
            "provision-delivery-replayer", tenant.Id.Value.ToString());
        var keyId = replayKey.Split('.')[0];
        using var replayApi = CreateApi(replaySettings);
        using var replay = CreateClient(replayApi);
        using var stale = await PostReplayAsync(replay, replayKey, path, 2);
        Assert.Equal(HttpStatusCode.Conflict, stale.StatusCode);

        await using (var fault = database.CreateContext())
        {
            await fault.Database.ExecuteSqlRawAsync(
                "ALTER TABLE delivery_replays ADD CONSTRAINT api_test_reject_replay CHECK (false) NOT VALID");
            try
            {
                using var failed = await PostReplayAsync(replay, replayKey, path, 1);
                Assert.Equal(HttpStatusCode.InternalServerError, failed.StatusCode);
                var unchanged = await fault.Deliveries.SingleAsync(d => d.EventId == eventId);
                Assert.Equal(DeliveryStatus.DeadLetter, unchanged.Status);
            }
            finally
            {
                await fault.Database.ExecuteSqlRawAsync("ALTER TABLE delivery_replays DROP CONSTRAINT api_test_reject_replay");
            }
        }

        var responses = await Task.WhenAll(
            PostReplayAsync(replay, replayKey, path, 1),
            PostReplayAsync(replay, replayKey, path, 1));
        using var accepted = Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Accepted);
        using var conflict = Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict);
        var receipt = await accepted.Content.ReadFromJsonAsync<DeliveryDto>();
        Assert.Equal(deliveryId, receipt!.Id);
        Assert.Equal("RetryScheduled", receipt.Status);
        Assert.Equal(1, receipt.AttemptCount);

        await using var verify = database.CreateContext();
        var saved = Assert.Single(await verify.Deliveries.Include(d => d.Attempts)
            .Where(d => d.EventId == eventId).ToListAsync());
        Assert.Equal(DeliveryStatus.RetryScheduled, saved.Status);
        Assert.Equal(originalAttemptId, Assert.Single(saved.Attempts).Id.Value);
        Assert.Null(saved.CompletedAt);
        var auditRows = await verify.Database.SqlQuery<int>($"""
            SELECT COUNT(*)::int AS "Value" FROM delivery_replays
            WHERE "DeliveryId" = {deliveryId} AND "TenantId" = {tenant.Id.Value}
                AND "RequestedByKeyId" = {keyId} AND "AttemptsBeforeReplay" = 1
            """).SingleAsync();
        Assert.Equal(1, auditRows);

        var inspection = await RunOperatorCommandAsync("inspect-event", tenant.Id.Value.ToString(),
            eventId.Value.ToString());
        using var document = JsonDocument.Parse(inspection[^1]);
        var inspected = Assert.Single(document.RootElement.EnumerateArray());
        var audit = Assert.Single(inspected.GetProperty("Replays").EnumerateArray());
        Assert.Equal(keyId, audit.GetProperty("RequestedByKeyId").GetString());
        Assert.Equal(1, audit.GetProperty("AttemptsBeforeReplay").GetInt32());
    }

    [Fact]
    public async Task ConcurrentRetriesAcrossHostsReturnOneEventAndOneDelivery()
    {
        var (tenant, _) = await SeedTenantsAsync();
        using var firstApi = CreateApi(tenant.Id, canPublish: true);
        using var secondApi = CreateApi(tenant.Id, canPublish: true);
        using var first = CreateClient(firstApi);
        using var second = CreateClient(secondApi);

        var ids = await Task.WhenAll(Enumerable.Range(0, 8)
            .Select(i => PublishWithKeyAsync(i % 2 == 0 ? first : second, "order-123")));

        await using var verify = database.CreateContext();
        var saved = Assert.Single(await verify.Events.Where(e => e.TenantId == tenant.Id).ToListAsync());
        Assert.All(ids, id => Assert.Equal(saved.Id.Value, id));
        var delivery = Assert.Single(await verify.Deliveries.Where(d => d.TenantId == tenant.Id).ToListAsync());
        var message = Assert.Single(await verify.DeliveryOutbox.Where(m => m.TenantId == tenant.Id).ToListAsync());
        Assert.Equal(delivery.Id, message.DeliveryId);
    }

    [Fact]
    public async Task AnExistingKeyRejectsDifferentPayloadAndDoesNotCrossTenantBoundaries()
    {
        var (tenant, otherTenant) = await SeedTenantsAsync();
        using var firstApi = CreateApi(tenant.Id, canPublish: true);
        using var secondApi = CreateApi(otherTenant.Id, canPublish: true);
        using var first = CreateClient(firstApi);
        using var second = CreateClient(secondApi);
        var original = await PublishWithKeyAsync(first, "order-123");

        using var conflict = PublishRequest("test." + Secret, idempotencyKey: "order-123", orderId: 456);
        using var response = await first.SendAsync(conflict);
        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);

        Assert.Equal(original, await PublishWithKeyAsync(first, "order-123"));
        Assert.NotEqual(original, await PublishWithKeyAsync(second, "order-123"));
        await using var verify = database.CreateContext();
        Assert.Equal(1, await verify.Events.CountAsync(e => e.TenantId == tenant.Id));
        Assert.Equal(1, await verify.Events.CountAsync(e => e.TenantId == otherTenant.Id));
    }

    [Theory]
    [InlineData("has a space")]
    [InlineData("one,two")]
    public async Task InvalidIdempotencyKeyIsRejectedWithoutWriting(string idempotencyKey)
    {
        var (tenant, _) = await SeedTenantsAsync();
        using var api = CreateApi(tenant.Id, canPublish: true);
        using var client = CreateClient(api);
        using var request = PublishRequest("test." + Secret, idempotencyKey: idempotencyKey);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        await using var verify = database.CreateContext();
        Assert.False(await verify.Events.AnyAsync(e => e.TenantId == tenant.Id));
    }

    [Fact]
    public async Task OperatorCanReplaceAndRevokePublisherKeyWithoutChangingItsTenant()
    {
        var (oldKey, oldSettings) = await ProvisionKeyAsync("provision-publisher", "rotation-test");
        var tenant = Assert.Single(oldSettings, pair => pair.Key.EndsWith(":TenantId", StringComparison.Ordinal)).Value!;
        var (replacementKey, replacementSettings) = await ProvisionKeyAsync("provision-publisher-key", tenant);
        Assert.NotEqual(oldKey, replacementKey);
        using var overlapApi = CreateApi(oldSettings.Concat(replacementSettings)
            .ToDictionary(pair => pair.Key, pair => pair.Value));
        using var overlap = CreateClient(overlapApi);
        const string route = "/api/v1/events";
        var body = new { eventType = "rotation.test", payload = new { verified = true } };
        using var oldResponse = await SendAsync(overlap, HttpMethod.Post, route, oldKey, body);
        using var newResponse = await SendAsync(overlap, HttpMethod.Post, route, replacementKey, body);
        Assert.Equal(HttpStatusCode.Accepted, oldResponse.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, newResponse.StatusCode);

        using var rotatedApi = CreateApi(replacementSettings);
        using var rotated = CreateClient(rotatedApi);
        using var revoked = await SendAsync(rotated, HttpMethod.Post, route, oldKey, body);
        using var accepted = await SendAsync(rotated, HttpMethod.Post, route, replacementKey, body);
        Assert.Equal(HttpStatusCode.Unauthorized, revoked.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, accepted.StatusCode);
        var id = TenantId.From(Guid.Parse(tenant));
        await using var verify = database.CreateContext();
        Assert.Equal(3, await verify.Events.CountAsync(e => e.TenantId == id));
    }

    [Fact]
    public async Task EmptyHeaderIsNotTreatedAsAnAbsentKey()
    {
        var (tenant, _) = await SeedTenantsAsync();
        using var api = CreateApi(tenant.Id, canPublish: true);
        using var body = new MemoryStream("""{"eventType":"order.created","payload":{}}"""u8.ToArray());
        var result = await api.Server.SendAsync(context =>
        {
            context.Request.Scheme = "https";
            context.Request.Method = HttpMethods.Post;
            context.Request.Path = "/api/v1/events";
            context.Request.ContentType = "application/json";
            context.Request.Body = body;
            context.Request.ContentLength = body.Length;
            context.Request.Headers.Authorization = "Bearer test." + Secret;
            context.Request.Headers["Idempotency-Key"] = string.Empty;
        });

        Assert.Equal(StatusCodes.Status400BadRequest, result.Response.StatusCode);
        await using var verify = database.CreateContext();
        Assert.False(await verify.Events.AnyAsync(e => e.TenantId == tenant.Id));
    }

    [Fact]
    public async Task FailedDeliveryInsertDoesNotAcceptOrPersistTheEvent()
    {
        var (tenant, _) = await SeedTenantsAsync();
        await using var verify = database.CreateContext();
        await verify.Database.ExecuteSqlRawAsync("""
            ALTER TABLE deliveries ADD CONSTRAINT api_test_reject_delivery CHECK (false) NOT VALID
            """);

        try
        {
            using var api = CreateApi(tenant.Id, canPublish: true);
            using var client = CreateClient(api);
            using var request = PublishRequest("test." + Secret, idempotencyKey: "recover-after-failure");
            using var response = await client.SendAsync(request);

            Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
            Assert.False(await verify.Events.AnyAsync(e => e.TenantId == tenant.Id));
        }
        finally
        {
            await verify.Database.ExecuteSqlRawAsync("ALTER TABLE deliveries DROP CONSTRAINT api_test_reject_delivery");
        }

        using var recoveredApi = CreateApi(tenant.Id, canPublish: true);
        using var recoveredClient = CreateClient(recoveredApi);
        await PublishWithKeyAsync(recoveredClient, "recover-after-failure", orderId: 456);
    }

    [Fact]
    public async Task ValidKeysAreNotAcceptedOverPlainHttp()
    {
        var (tenant, _) = await SeedTenantsAsync();
        using var api = CreateApi(tenant.Id, canPublish: true);
        using var client = CreateClient(api);
        client.BaseAddress = new Uri("http://localhost");
        using var request = PublishRequest("test." + Secret);
        using var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        await using var verify = database.CreateContext();
        Assert.False(await verify.Events.AnyAsync(e => e.TenantId == tenant.Id));
    }

    [Fact]
    public async Task OperatorCommandCreatesTenantAndIssuesAUsableKeyWithoutStoringTheSecretInConfiguration()
    {
        var tenantName = $"cli-publisher-{Guid.NewGuid():N}";
        var (key, settings) = await ProvisionKeyAsync("provision-publisher", tenantName);
        using var api = CreateApi(settings);
        using var client = CreateClient(api);
        using var request = PublishRequest(key);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);

        await using var verify = database.CreateContext();
        var tenant = await verify.Tenants.SingleAsync(t => t.Name == tenantName);
        Assert.True(await verify.Events.AnyAsync(e => e.TenantId == tenant.Id));
        Assert.False(await verify.DeliveryOutbox.AnyAsync(message => message.TenantId == tenant.Id));
    }

    private async Task<(string Key, Dictionary<string, string?> Settings)> ProvisionKeyAsync(
        string command, string argument)
    {
        var output = await RunOperatorCommandAsync(command, argument);
        const string keyPrefix = "Client key (shown once): ";
        var keyLine = Assert.Single(output, line => line.StartsWith(keyPrefix, StringComparison.Ordinal));
        var key = keyLine[keyPrefix.Length..];
        var settings = output.Where(line => line.StartsWith("ApiKeys__", StringComparison.Ordinal))
            .Select(line => line.Split('=', 2))
            .ToDictionary(pair => pair[0].Replace("__", ":"), pair => (string?)pair[1]);
        Assert.Equal(3, settings.Count);
        Assert.True(settings.Values.All(value => !value!.Contains(key.Split('.')[1], StringComparison.Ordinal)),
            "The raw secret must not appear in the API configuration.");

        return (key, settings);
    }

    private async Task<string[]> RunOperatorCommandAsync(params string[] arguments)
    {
        var startInfo = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
        {
            ArgumentList = { typeof(Program).Assembly.Location },
            RedirectStandardOutput = true,
            RedirectStandardError = true
        };
        foreach (var argument in arguments)
            startInfo.ArgumentList.Add(argument);
        startInfo.Environment["ConnectionStrings__EventFlow"] = database.ConnectionString;
        using var process = Process.Start(startInfo)!;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        var outputTask = process.StandardOutput.ReadToEndAsync(timeout.Token);
        var errorTask = process.StandardError.ReadToEndAsync(timeout.Token);
        await process.WaitForExitAsync(timeout.Token);
        Assert.True(process.ExitCode == 0, $"Operator command failed with exit code {process.ExitCode}: {await errorTask}");
        return (await outputTask).Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
    }

    private static async Task<Guid> PublishWithKeyAsync(HttpClient client, string key, int orderId = 123)
    {
        using var request = PublishRequest("test." + Secret, idempotencyKey: key, orderId: orderId);
        using var response = await client.SendAsync(request);
        Assert.Equal(HttpStatusCode.Accepted, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<Receipt>())!.Id;
    }

    private static HttpRequestMessage PublishRequest(
        string? key, Guid? suppliedTenant = null, string? idempotencyKey = null, int orderId = 123)
    {
        var body = new Dictionary<string, object>
        {
            ["eventType"] = "order.created",
            ["payload"] = new { orderId }
        };
        if (suppliedTenant is { } tenantId)
            body.Add("tenantId", tenantId);

        var request = new HttpRequestMessage(HttpMethod.Post, "/api/v1/events")
        {
            Content = JsonContent.Create(body)
        };
        if (key is not null)
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        if (idempotencyKey is not null)
            request.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey);
        return request;
    }

    private static HttpClient CreateClient(WebApplicationFactory<Program> api) =>
        api.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });

    private static async Task<HttpResponseMessage> PostReplayAsync(
        HttpClient client, string key, string path, int expectedAttemptCount)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, path)
        {
            Content = JsonContent.Create(new { expectedAttemptCount })
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        return await client.SendAsync(request);
    }

    private static async Task<HttpResponseMessage> SendAsync(
        HttpClient client, HttpMethod method, string path, string key, object? body = null)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
        if (body is not null)
            request.Content = JsonContent.Create(body);
        return await client.SendAsync(request);
    }

    private WebApplicationFactory<Program> CreateApi(
        TenantId tenantId, bool canPublish, bool canReplayDeliveries = false) =>
        CreateApi(new Dictionary<string, string?>
        {
            ["ApiKeys:test:TenantId"] = tenantId.Value.ToString(),
            ["ApiKeys:test:SecretHash"] = Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(Secret))),
            ["ApiKeys:test:CanPublish"] = canPublish.ToString(),
            ["ApiKeys:test:CanReplayDeliveries"] = canReplayDeliveries.ToString()
        });

    private WebApplicationFactory<Program> CreateApi(Dictionary<string, string?> settings)
    {
        settings.TryAdd("ConnectionStrings:EventFlow", database.ConnectionString);
        return new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(settings)));
    }

    private async Task<(Tenant Tenant, Tenant OtherTenant)> SeedTenantsAsync()
    {
        var now = DateTimeOffset.UtcNow;
        var tenant = Tenant.Create("publisher", now);
        var otherTenant = Tenant.Create("other", now);
        await using var db = database.CreateContext();
        db.AddRange(tenant, otherTenant,
            Endpoint.Create(tenant.Id, WebhookUrl.Create("https://example.com/own"), now),
            Endpoint.Create(otherTenant.Id, WebhookUrl.Create("https://example.com/other"), now));
        await db.SaveChangesAsync();
        return (tenant, otherTenant);
    }

    private sealed record Receipt(Guid Id);
}
