
using EventFlow.Domain.Common;
using EventFlow.Domain.Entities;
using EventFlow.Domain.Enums;
using EventFlow.Domain.Events.DomainEvents;
using EventFlow.Domain.Exceptions;
using EventFlow.Domain.ValueObjects;
using Xunit;

using DomainEventEntity = EventFlow.Domain.Entities.Event;

namespace EventFlow.Domain.Tests;

public sealed class StronglyTypedIdTests
{
    [Fact]
    public void AllIds_ShouldGenerateUniqueNonEmptyValues()
    {
        AssertId(TenantId.New, TenantId.From);
        AssertId(EventId.New, EventId.From);
        AssertId(EndpointId.New, EndpointId.From);
        AssertId(DeliveryId.New, DeliveryId.From);
        AssertId(DeliveryAttemptId.New, DeliveryAttemptId.From);
    }

    [Fact]
    public void AllIds_ShouldRejectEmptyGuid()
    {
        Assert.Throws<ArgumentException>(() => TenantId.From(Guid.Empty));
        Assert.Throws<ArgumentException>(() => EventId.From(Guid.Empty));
        Assert.Throws<ArgumentException>(() => EndpointId.From(Guid.Empty));
        Assert.Throws<ArgumentException>(() => DeliveryId.From(Guid.Empty));
        Assert.Throws<ArgumentException>(() => DeliveryAttemptId.From(Guid.Empty));
    }

    private static void AssertId<TId>(
        Func<TId> create,
        Func<Guid, TId> from)
        where TId : struct, IStronglyTypedId
    {
        var first = create();
        var second = create();

        Assert.NotEqual(Guid.Empty, first.Value);
        Assert.NotEqual(first.Value, second.Value);
        Assert.Equal(first, from(first.Value));
    }
}

public sealed class WebhookUrlTests
{
    [Theory]
    [InlineData("https://example.com/webhook")]
    [InlineData("http://localhost:5000/events")]
    public void Create_ShouldAcceptHttpAndHttpsUrls(string value)
    {
        var url = WebhookUrl.Create(value);

        Assert.NotNull(url);
        Assert.Equal(value, url.Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("relative/path")]
    [InlineData("ftp://example.com/file")]
    [InlineData("file:///tmp/test")]
    public void Create_ShouldRejectInvalidUrls(string value)
    {
        Assert.Throws<ArgumentException>(
            () => WebhookUrl.Create(value));
    }

    [Fact]
    public void EqualUrls_ShouldBeEqual()
    {
        var first = WebhookUrl.Create("https://example.com/hook");
        var second = WebhookUrl.Create("https://example.com/hook");

        Assert.Equal(first, second);
    }
}

public sealed class EventTypeTests
{
    [Fact]
    public void Create_ShouldTrimValue()
    {
        var eventType = EventType.Create("  order.created  ");

        Assert.Equal("order.created", eventType.Value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Create_ShouldRejectEmptyValues(string value)
    {
        Assert.Throws<ArgumentException>(
            () => EventType.Create(value));
    }

    [Fact]
    public void Create_ShouldRejectValuesLongerThan200Characters()
    {
        var value = new string('a', 201);

        Assert.Throws<ArgumentException>(
            () => EventType.Create(value));
    }

    [Fact]
    public void EqualValues_ShouldBeEqual()
    {
        Assert.Equal(
            EventType.Create("order.created"),
            EventType.Create("order.created"));
    }
}

public sealed class DeliveryPayloadTests
{
    [Theory]
    [InlineData("{\"id\":1}")]
    [InlineData("[1,2,3]")]
    [InlineData("\"hello\"")]
    [InlineData("123")]
    [InlineData("true")]
    public void Create_ShouldAcceptValidJson(string json)
    {
        var payload = DeliveryPayload.Create(json);

        Assert.Equal(json, payload.Json);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("{invalid}")]
    [InlineData("{\"id\":")]
    public void Create_ShouldRejectInvalidJson(string json)
    {
        Assert.Throws<ArgumentException>(
            () => DeliveryPayload.Create(json));
    }

    [Fact]
    public void EqualJson_ShouldProduceEqualPayloads()
    {
        var first = DeliveryPayload.Create("{\"id\":1}");
        var second = DeliveryPayload.Create("{\"id\":1}");

        Assert.Equal(first, second);
    }
}

public sealed class RetryPolicyTests
{
    private static RetryPolicy CreatePolicy() =>
        RetryPolicy.Create(
            maxAttempts: 5,
            initialDelay: TimeSpan.FromSeconds(10),
            maxDelay: TimeSpan.FromMinutes(1),
            backoffMultiplier: 2m);

    [Fact]
    public void Create_ShouldRejectInvalidMaxAttempts()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => RetryPolicy.Create(
                0,
                TimeSpan.FromSeconds(1),
                TimeSpan.FromSeconds(10),
                2m));
    }

    [Fact]
    public void Create_ShouldRejectNonPositiveInitialDelay()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => RetryPolicy.Create(
                3,
                TimeSpan.Zero,
                TimeSpan.FromSeconds(10),
                2m));
    }

    [Fact]
    public void Create_ShouldRejectMaxDelayLessThanInitialDelay()
    {
        Assert.Throws<ArgumentException>(
            () => RetryPolicy.Create(
                3,
                TimeSpan.FromSeconds(10),
                TimeSpan.FromSeconds(5),
                2m));
    }

    [Fact]
    public void Create_ShouldRejectMultiplierLessThanOne()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => RetryPolicy.Create(
                3,
                TimeSpan.FromSeconds(1),
                TimeSpan.FromSeconds(10),
                0.5m));
    }

    [Fact]
    public void CalculateDelay_ShouldUseExponentialBackoff()
    {
        var policy = CreatePolicy();

        Assert.Equal(TimeSpan.FromSeconds(10), policy.CalculateDelay(1));
        Assert.Equal(TimeSpan.FromSeconds(20), policy.CalculateDelay(2));
        Assert.Equal(TimeSpan.FromSeconds(40), policy.CalculateDelay(3));
    }

    [Fact]
    public void CalculateDelay_ShouldRespectMaximumDelay()
    {
        var policy = CreatePolicy();

        Assert.Equal(
            TimeSpan.FromMinutes(1),
            policy.CalculateDelay(10));
    }

    [Fact]
    public void CalculateDelay_ShouldRejectInvalidRetryNumber()
    {
        var policy = CreatePolicy();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => policy.CalculateDelay(0));
    }
}

public sealed class TenantTests
{
    private static readonly DateTimeOffset Timestamp =
        new(2026, 1, 1, 12, 0, 0, TimeSpan.FromHours(5));

    [Fact]
    public void Create_ShouldGenerateIdAndNormalizeName()
    {
        var tenant = Tenant.Create("  Acme  ", Timestamp);

        Assert.NotEqual(Guid.Empty, tenant.Id.Value);
        Assert.Equal("Acme", tenant.Name);
        Assert.Equal(TimeSpan.Zero, tenant.CreatedAt.Offset);
    }

    [Fact]
    public void Create_ShouldRejectEmptyName()
    {
        Assert.Throws<ArgumentException>(
            () => Tenant.Create(" ", Timestamp));
    }

    [Fact]
    public void Create_ShouldRejectNameLongerThan200Characters()
    {
        Assert.Throws<ArgumentException>(
            () => Tenant.Create(new string('a', 201), Timestamp));
    }

    [Fact]
    public void Rename_ShouldUpdateName()
    {
        var tenant = Tenant.Create("Old", Timestamp);

        tenant.Rename("  New  ");

        Assert.Equal("New", tenant.Name);
    }

    [Fact]
    public void Rename_ShouldRejectInvalidName()
    {
        var tenant = Tenant.Create("Acme", Timestamp);

        Assert.Throws<ArgumentException>(
            () => tenant.Rename(" "));

        Assert.Equal("Acme", tenant.Name);
    }
}

public sealed class EventTests
{
    private static readonly DateTimeOffset Timestamp =
        new(2026, 1, 1, 12, 0, 0, TimeSpan.FromHours(5));

    [Fact]
    public void Create_ShouldInitializeEventAndRaiseEventReceived()
    {
        var tenantId = TenantId.New();

        var domainEvent = DomainEventEntity.Create(
            tenantId,
            EventType.Create("order.created"),
            DeliveryPayload.Create("{\"id\":123}"),
            Timestamp,
            Timestamp);

        Assert.NotEqual(Guid.Empty, domainEvent.Id.Value);
        Assert.Equal(tenantId, domainEvent.TenantId);
        Assert.Equal("order.created", domainEvent.EventType.Value);
        Assert.Equal(TimeSpan.Zero, domainEvent.OccurredAt.Offset);
        Assert.Equal(TimeSpan.Zero, domainEvent.CreatedAt.Offset);

        var received = Assert.IsType<EventReceived>(
            Assert.Single(domainEvent.DomainEvents));

        Assert.Equal(domainEvent.Id, received.EventId);
        Assert.Equal(tenantId, received.TenantId);
        Assert.Equal("order.created", received.EventType);
    }

    [Fact]
    public void Create_ShouldRejectEmptyTenantId()
    {
        Assert.Throws<ArgumentException>(
            () => DomainEventEntity.Create(
                default,
                EventType.Create("order.created"),
                DeliveryPayload.Create("{}"),
                Timestamp,
                Timestamp));
    }

    [Fact]
    public void ClearDomainEvents_ShouldRemoveAllEvents()
    {
        var domainEvent = DomainEventEntity.Create(
            TenantId.New(),
            EventType.Create("order.created"),
            DeliveryPayload.Create("{}"),
            Timestamp,
            Timestamp);

        Assert.Single(domainEvent.DomainEvents);

        domainEvent.ClearDomainEvents();

        Assert.Empty(domainEvent.DomainEvents);
    }
}

public sealed class EndpointTests
{
    private static readonly DateTimeOffset Timestamp =
        new(2026, 1, 1, 12, 0, 0, TimeSpan.FromHours(5));

    [Fact]
    public void Create_ShouldInitializeActiveEndpoint()
    {
        var tenantId = TenantId.New();

        var endpoint = Endpoint.Create(
            tenantId,
            WebhookUrl.Create("https://example.com/hook"),
            Timestamp);

        Assert.NotEqual(Guid.Empty, endpoint.Id.Value);
        Assert.Equal(tenantId, endpoint.TenantId);
        Assert.True(endpoint.IsActive);
        Assert.Equal(TimeSpan.Zero, endpoint.CreatedAt.Offset);
    }

    [Fact]
    public void Create_ShouldRejectEmptyTenantId()
    {
        Assert.Throws<ArgumentException>(
            () => Endpoint.Create(
                default,
                WebhookUrl.Create("https://example.com"),
                Timestamp));
    }

    [Fact]
    public void DeactivateAndActivate_ShouldChangeState()
    {
        var endpoint = Endpoint.Create(
            TenantId.New(),
            WebhookUrl.Create("https://example.com"),
            Timestamp);

        endpoint.Deactivate();

        Assert.False(endpoint.IsActive);

        endpoint.Activate();

        Assert.True(endpoint.IsActive);
    }
}

public sealed class DeliveryTests
{
    private static readonly DateTimeOffset Timestamp =
        new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private static readonly RetryPolicy RetryPolicy =
        RetryPolicy.Create(
            maxAttempts: 3,
            initialDelay: TimeSpan.FromSeconds(10),
            maxDelay: TimeSpan.FromMinutes(1),
            backoffMultiplier: 2m);

    private static Delivery CreateDelivery() =>
        Delivery.Create(
            TenantId.New(),
            EventId.New(),
            EndpointId.New(),
            Timestamp);

    [Fact]
    public void Create_ShouldStartInPendingState()
    {
        var delivery = CreateDelivery();

        Assert.Equal(DeliveryStatus.Pending, delivery.Status);
        Assert.Equal(0, delivery.AttemptCount);
        Assert.Empty(delivery.Attempts);
        Assert.Null(delivery.CompletedAt);
        Assert.Null(delivery.NextAttemptAt);
        Assert.IsType<DeliveryCreated>(
            Assert.Single(delivery.DomainEvents));
    }

    [Fact]
    public void Create_ShouldRejectEmptyIdentifiers()
    {
        Assert.Throws<ArgumentException>(
            () => Delivery.Create(
                default,
                EventId.New(),
                EndpointId.New(),
                Timestamp));

        Assert.Throws<ArgumentException>(
            () => Delivery.Create(
                TenantId.New(),
                default,
                EndpointId.New(),
                Timestamp));

        Assert.Throws<ArgumentException>(
            () => Delivery.Create(
                TenantId.New(),
                EventId.New(),
                default,
                Timestamp));
    }

    [Fact]
    public void StartAttempt_ShouldMoveDeliveryToInProgress()
    {
        var delivery = CreateDelivery();

        var attempt = delivery.StartAttempt(Timestamp);

        Assert.Equal(DeliveryStatus.InProgress, delivery.Status);
        Assert.Equal(1, delivery.AttemptCount);
        Assert.Single(delivery.Attempts);

        Assert.Equal(1, attempt.AttemptNumber);
        Assert.Equal(DeliveryAttemptStatus.InProgress, attempt.Status);
        Assert.Equal(delivery.Id, attempt.DeliveryId);
        Assert.Equal(TimeSpan.Zero, attempt.StartedAt.Offset);
    }

    [Fact]
    public void StartAttempt_ShouldRejectInvalidState()
    {
        var delivery = CreateDelivery();

        delivery.StartAttempt(Timestamp);

        Assert.Throws<InvalidOperationException>(
            () => delivery.StartAttempt(Timestamp.AddSeconds(1)));
    }

    [Fact]
    public void MarkAttemptSucceeded_ShouldCompleteDelivery()
    {
        var delivery = CreateDelivery();
        var attempt = delivery.StartAttempt(Timestamp);

        var completedAt = Timestamp.AddSeconds(5);

        delivery.MarkAttemptSucceeded(
            attempt.Id,
            completedAt,
            200);

        Assert.Equal(DeliveryStatus.Succeeded, delivery.Status);
        Assert.Equal(DeliveryAttemptStatus.Succeeded, attempt.Status);
        Assert.Equal(200, attempt.HttpStatusCode);
        Assert.Equal(completedAt, delivery.CompletedAt);
        Assert.Null(delivery.NextAttemptAt);
        Assert.Null(delivery.LastError);

        Assert.IsType<DeliverySucceeded>(
            delivery.DomainEvents.Last());
    }

    [Fact]
    public void MarkAttemptSucceeded_ShouldRejectNon2xxStatusCode()
    {
        var delivery = CreateDelivery();
        var attempt = delivery.StartAttempt(Timestamp);

        Assert.Throws<ArgumentOutOfRangeException>(
            () => delivery.MarkAttemptSucceeded(
                attempt.Id,
                Timestamp.AddSeconds(1),
                500));

        Assert.Equal(DeliveryStatus.InProgress, delivery.Status);
        Assert.Equal(DeliveryAttemptStatus.InProgress, attempt.Status);
    }

    [Fact]
    public void MarkAttemptSucceeded_ShouldRejectUnknownAttempt()
    {
        var delivery = CreateDelivery();

        delivery.StartAttempt(Timestamp);

        Assert.Throws<InvalidOperationException>(
            () => delivery.MarkAttemptSucceeded(
                DeliveryAttemptId.New(),
                Timestamp.AddSeconds(1),
                200));
    }

    [Fact]
    public void HandleFailedAttempt_ShouldScheduleRetry()
    {
        var delivery = CreateDelivery();
        var attempt = delivery.StartAttempt(Timestamp);

        var completedAt = Timestamp.AddSeconds(2);

        delivery.HandleFailedAttempt(
            attempt.Id,
            completedAt,
            RetryPolicy,
            "  Server error  ",
            500);

        Assert.Equal(DeliveryStatus.RetryScheduled, delivery.Status);
        Assert.Equal(DeliveryAttemptStatus.Failed, attempt.Status);
        Assert.Equal("Server error", attempt.ErrorMessage);
        Assert.Equal("Server error", delivery.LastError);

        Assert.Equal(
            completedAt.AddSeconds(10),
            delivery.NextAttemptAt);

        Assert.Null(delivery.CompletedAt);

        Assert.IsType<DeliveryRetryScheduled>(
            delivery.DomainEvents.Last());
    }

    [Fact]
    public void HandleFailedAttempt_ShouldExhaustDeliveryAfterMaxAttempts()
    {
        var policy = RetryPolicy.Create(
            1,
            TimeSpan.FromSeconds(10),
            TimeSpan.FromMinutes(1),
            2m);

        var delivery = CreateDelivery();
        var attempt = delivery.StartAttempt(Timestamp);

        var completedAt = Timestamp.AddSeconds(2);

        delivery.HandleFailedAttempt(
            attempt.Id,
            completedAt,
            policy,
            "Permanent failure",
            500);

        Assert.Equal(DeliveryStatus.DeadLetter, delivery.Status);
        Assert.Equal(DeliveryAttemptStatus.Failed, attempt.Status);
        Assert.Equal(completedAt, delivery.CompletedAt);
        Assert.Null(delivery.NextAttemptAt);
        Assert.Equal("Permanent failure", delivery.LastError);

        Assert.IsType<DeliveryExhausted>(
            delivery.DomainEvents.Last());
    }

    [Fact]
    public void HandleTimedOutAttempt_ShouldScheduleRetry()
    {
        var delivery = CreateDelivery();
        var attempt = delivery.StartAttempt(Timestamp);

        var completedAt = Timestamp.AddSeconds(5);

        delivery.HandleTimedOutAttempt(
            attempt.Id,
            completedAt,
            RetryPolicy);

        Assert.Equal(DeliveryStatus.RetryScheduled, delivery.Status);
        Assert.Equal(DeliveryAttemptStatus.TimedOut, attempt.Status);
        Assert.Equal(
            "Delivery attempt timed out.",
            delivery.LastError);

        Assert.Equal(
            completedAt.AddSeconds(10),
            delivery.NextAttemptAt);
    }

    [Fact]
    public void Retry_ShouldCreateNextAttemptWithIncrementedNumber()
    {
        var delivery = CreateDelivery();

        var first = delivery.StartAttempt(Timestamp);

        delivery.HandleFailedAttempt(
            first.Id,
            Timestamp.AddSeconds(1),
            RetryPolicy,
            "Temporary error");

        var secondStartedAt = Timestamp.AddSeconds(20);
        var second = delivery.StartAttempt(secondStartedAt);

        Assert.Equal(2, delivery.AttemptCount);
        Assert.Equal(2, second.AttemptNumber);
        Assert.Equal(DeliveryStatus.InProgress, delivery.Status);
        Assert.Equal(2, delivery.Attempts.Count);
        Assert.Null(delivery.NextAttemptAt);
    }

    [Fact]
    public void CompletedAttempt_ShouldNotBeCompletedAgain()
    {
        var delivery = CreateDelivery();
        var attempt = delivery.StartAttempt(Timestamp);

        delivery.MarkAttemptSucceeded(
            attempt.Id,
            Timestamp.AddSeconds(1),
            200);

        Assert.Throws<InvalidOperationException>(
            () => delivery.MarkAttemptSucceeded(
                attempt.Id,
                Timestamp.AddSeconds(2),
                200));
    }

    [Fact]
    public void FailedAttempt_ShouldRejectEmptyErrorMessage()
    {
        var delivery = CreateDelivery();
        var attempt = delivery.StartAttempt(Timestamp);

        Assert.Throws<ArgumentException>(
            () => delivery.HandleFailedAttempt(
                attempt.Id,
                Timestamp.AddSeconds(1),
                RetryPolicy,
                " "));

        Assert.Equal(DeliveryStatus.InProgress, delivery.Status);
        Assert.Equal(DeliveryAttemptStatus.InProgress, attempt.Status);
    }

    [Fact]
    public void Attempt_ShouldRejectCompletionBeforeStart()
    {
        var delivery = CreateDelivery();
        var attempt = delivery.StartAttempt(Timestamp);

        Assert.Throws<ArgumentException>(
            () => delivery.MarkAttemptSucceeded(
                attempt.Id,
                Timestamp.AddSeconds(-1),
                200));

        Assert.Equal(DeliveryStatus.InProgress, delivery.Status);
    }
}

public sealed class DomainExceptionTests
{
    [Fact]
    public void DomainException_ShouldPreserveMessage()
    {
        var exception = new DomainException("Domain error");

        Assert.Equal("Domain error", exception.Message);
    }

    [Fact]
    public void DomainException_ShouldPreserveInnerException()
    {
        var inner = new InvalidOperationException("Inner error");

        var exception = new DomainException("Domain error", inner);

        Assert.Same(inner, exception.InnerException);
    }
}
