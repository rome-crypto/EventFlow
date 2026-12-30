using EventFlow.Domain.Common;
using EventFlow.Domain.Enums;
using EventFlow.Domain.Events.DomainEvents;
using EventFlow.Domain.ValueObjects;

namespace EventFlow.Domain.Entities;

public sealed class Delivery : AggregateRoot<DeliveryId>
{
    private readonly List<DeliveryAttempt> _attempts = [];
    private readonly List<DeliveryReplay> _replays = [];

    private Delivery() { }

    public TenantId TenantId { get; private set; }

    public EventId EventId { get; private set; }

    public EndpointId EndpointId { get; private set; }

    public DeliveryStatus Status { get; private set; }

    public int AttemptCount { get; private set; }
    public int AttemptsBeforeReplay { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? NextAttemptAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public string? LastError { get; private set; }

    public IReadOnlyCollection<DeliveryAttempt> Attempts =>
        _attempts.AsReadOnly();
    public IReadOnlyCollection<DeliveryReplay> Replays => _replays.AsReadOnly();

    private Delivery(
        DeliveryId id,
        TenantId tenantId,
        EventId eventId,
        EndpointId endpointId,
        DateTimeOffset createdAt)
        : base(id)
    {
        TenantId = tenantId;
        EventId = eventId;
        EndpointId = endpointId;
        Status = DeliveryStatus.Pending;
        CreatedAt = createdAt.ToUniversalTime();
    }

    public static Delivery Create(
        TenantId tenantId,
        EventId eventId,
        EndpointId endpointId,
        DateTimeOffset createdAt)
    {
        if (tenantId.Value == Guid.Empty)
            throw new ArgumentException("TenantId cannot be empty.");

        if (eventId.Value == Guid.Empty)
            throw new ArgumentException("EventId cannot be empty.");

        if (endpointId.Value == Guid.Empty)
            throw new ArgumentException("EndpointId cannot be empty.");

        var delivery = new Delivery(
            DeliveryId.New(),
            tenantId,
            eventId,
            endpointId,
            createdAt);

        delivery.RaiseDomainEvent(
            new DeliveryCreated(
                delivery.Id,
                tenantId,
                eventId,
                endpointId,
                delivery.CreatedAt));

        return delivery;
    }

    public DeliveryAttempt StartAttempt(DateTimeOffset startedAt)
    {
        if (Status != DeliveryStatus.Pending &&
            Status != DeliveryStatus.RetryScheduled)
        {
            throw new InvalidOperationException(
                $"Cannot start delivery attempt from status {Status}.");
        }

        var attempt = DeliveryAttempt.Create(
            Id,
            AttemptCount + 1,
            startedAt);

        _attempts.Add(attempt);
        AttemptCount++;

        Status = DeliveryStatus.InProgress;
        NextAttemptAt = null;

        return attempt;
    }

    public void ScheduleReplay(string requestedByKeyId, DateTimeOffset requestedAt)
    {
        if (Status != DeliveryStatus.DeadLetter)
            throw new InvalidOperationException("Only a dead-letter delivery can be replayed.");
        ArgumentException.ThrowIfNullOrWhiteSpace(requestedByKeyId);

        AttemptsBeforeReplay = AttemptCount;
        Status = DeliveryStatus.RetryScheduled;
        NextAttemptAt = requestedAt.ToUniversalTime();
        CompletedAt = null;
        LastError = null;
        _replays.Add(new DeliveryReplay(Id, TenantId, AttemptCount, requestedByKeyId, requestedAt));
    }

    public void MarkAttemptSucceeded(
        DeliveryAttemptId attemptId,
        DateTimeOffset completedAt,
        int httpStatusCode)
    {
        var attempt = GetCurrentAttempt(attemptId);

        attempt.MarkSucceeded(completedAt, httpStatusCode);

        Status = DeliveryStatus.Succeeded;
        CompletedAt = completedAt.ToUniversalTime();
        LastError = null;
        NextAttemptAt = null;

        RaiseDomainEvent(
            new DeliverySucceeded(
                Id,
                attempt.Id,
                attempt.AttemptNumber,
                httpStatusCode,
                CompletedAt.Value));
    }

    public void HandleFailedAttempt(
        DeliveryAttemptId attemptId,
        DateTimeOffset completedAt,
        RetryPolicy retryPolicy,
        string errorMessage,
        int? httpStatusCode = null,
        TimeSpan? retryAfter = null)
    {
        ArgumentNullException.ThrowIfNull(retryPolicy);

        var attempt = GetCurrentAttempt(attemptId);

        attempt.MarkFailed(
            completedAt,
            errorMessage,
            httpStatusCode);

        ProcessFailedAttempt(
            attempt,
            completedAt,
            retryPolicy,
            errorMessage,
            httpStatusCode,
            retryAfter);
    }

    public void HandleTimedOutAttempt(
        DeliveryAttemptId attemptId,
        DateTimeOffset completedAt,
        RetryPolicy retryPolicy,
        string? errorMessage = null)
    {
        ArgumentNullException.ThrowIfNull(retryPolicy);

        var attempt = GetCurrentAttempt(attemptId);

        var normalizedError = string.IsNullOrWhiteSpace(errorMessage)
            ? "Delivery attempt timed out."
            : errorMessage.Trim();

        attempt.MarkTimedOut(completedAt, normalizedError);

        ProcessFailedAttempt(
            attempt,
            completedAt,
            retryPolicy,
            normalizedError,
            null,
            null);
    }

    private void ProcessFailedAttempt(
        DeliveryAttempt attempt,
        DateTimeOffset completedAt,
        RetryPolicy retryPolicy,
        string errorMessage,
        int? httpStatusCode,
        TimeSpan? retryAfter)
    {
        var utcCompletedAt = completedAt.ToUniversalTime();

        LastError = errorMessage.Trim();

        RaiseDomainEvent(
            new DeliveryFailed(
                Id,
                attempt.Id,
                attempt.AttemptNumber,
                LastError,
                httpStatusCode,
                utcCompletedAt));

        var attemptsInCurrentRun = AttemptCount - AttemptsBeforeReplay;
        if (attemptsInCurrentRun >= retryPolicy.MaxAttempts)
        {
            Status = DeliveryStatus.DeadLetter;
            CompletedAt = utcCompletedAt;
            NextAttemptAt = null;

            RaiseDomainEvent(
                new DeliveryExhausted(
                    Id,
                    AttemptCount,
                    LastError,
                    utcCompletedAt));

            return;
        }

        var delay = retryPolicy.CalculateDelay(attemptsInCurrentRun);

        if (retryAfter is { } requestedDelay && requestedDelay > delay)
            delay = requestedDelay > retryPolicy.MaxDelay ? retryPolicy.MaxDelay : requestedDelay;

        var nextAttemptAt = utcCompletedAt.Add(delay);

        Status = DeliveryStatus.RetryScheduled;
        NextAttemptAt = nextAttemptAt;

        RaiseDomainEvent(
            new DeliveryRetryScheduled(
                Id,
                AttemptCount,
                nextAttemptAt,
                utcCompletedAt));
    }

    private DeliveryAttempt GetCurrentAttempt(
        DeliveryAttemptId attemptId)
    {
        if (Status != DeliveryStatus.InProgress)
            throw new InvalidOperationException(
                $"Delivery is not in progress. Current status: {Status}.");

        var attempt = _attempts.SingleOrDefault(a => a.AttemptNumber == AttemptCount);

        if (attempt is null || attempt.Id != attemptId)
            throw new InvalidOperationException(
                "The specified attempt is not the current delivery attempt.");

        if (attempt.Status != DeliveryAttemptStatus.InProgress)
            throw new InvalidOperationException(
                "Current delivery attempt has already been completed.");

        return attempt;
    }
}
