using EventFlow.Domain.Common;
using EventFlow.Domain.Enums;
using EventFlow.Domain.ValueObjects;

namespace EventFlow.Domain.Entities;

public sealed class DeliveryAttempt : Entity<DeliveryAttemptId>
{
    private DeliveryAttempt() { }

    public DeliveryId DeliveryId { get; private set; }

    public int AttemptNumber { get; private set; }

    public DeliveryAttemptStatus Status { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }

    public DateTimeOffset? CompletedAt { get; private set; }

    public int? HttpStatusCode { get; private set; }

    public string? ErrorMessage { get; private set; }

    public TimeSpan? Duration { get; private set; }

    private DeliveryAttempt(
        DeliveryAttemptId id,
        DeliveryId deliveryId,
        int attemptNumber,
        DateTimeOffset startedAt)
        : base(id)
    {
        DeliveryId = deliveryId;
        AttemptNumber = attemptNumber;
        Status = DeliveryAttemptStatus.InProgress;
        StartedAt = startedAt.ToUniversalTime();
    }

    internal static DeliveryAttempt Create(
        DeliveryId deliveryId,
        int attemptNumber,
        DateTimeOffset startedAt)
    {
        if (deliveryId.Value == Guid.Empty)
            throw new ArgumentException(
                "DeliveryId cannot be empty.");

        if (attemptNumber < 1)
            throw new ArgumentOutOfRangeException(
                nameof(attemptNumber));

        return new DeliveryAttempt(
            DeliveryAttemptId.New(),
            deliveryId,
            attemptNumber,
            startedAt);
    }

    internal void MarkSucceeded(
        DateTimeOffset completedAt,
        int httpStatusCode)
    {
        EnsureInProgress();

        if (httpStatusCode < 200 || httpStatusCode >= 300)
            throw new ArgumentOutOfRangeException(
                nameof(httpStatusCode),
                "Successful HTTP status code must be between 200 and 299.");

        Complete(
            DeliveryAttemptStatus.Succeeded,
            completedAt,
            httpStatusCode,
            null);
    }

    internal void MarkFailed(
        DateTimeOffset completedAt,
        string errorMessage,
        int? httpStatusCode = null)
    {
        EnsureInProgress();

        if (string.IsNullOrWhiteSpace(errorMessage))
            throw new ArgumentException(
                "Error message cannot be empty.",
                nameof(errorMessage));

        if (httpStatusCode is < 100 or > 599)
            throw new ArgumentOutOfRangeException(
                nameof(httpStatusCode));

        Complete(
            DeliveryAttemptStatus.Failed,
            completedAt,
            httpStatusCode,
            errorMessage.Trim());
    }

    internal void MarkTimedOut(
        DateTimeOffset completedAt,
        string? errorMessage = null)
    {
        EnsureInProgress();

        Complete(
            DeliveryAttemptStatus.TimedOut,
            completedAt,
            null,
            errorMessage?.Trim());
    }

    private void Complete(
        DeliveryAttemptStatus status,
        DateTimeOffset completedAt,
        int? httpStatusCode,
        string? errorMessage)
    {
        var utcCompletedAt = completedAt.ToUniversalTime();

        if (utcCompletedAt < StartedAt)
            throw new ArgumentException(
                "Completion time cannot precede start time.",
                nameof(completedAt));

        Status = status;
        CompletedAt = utcCompletedAt;
        HttpStatusCode = httpStatusCode;
        ErrorMessage = errorMessage;
        Duration = utcCompletedAt - StartedAt;
    }

    private void EnsureInProgress()
    {
        if (Status != DeliveryAttemptStatus.InProgress)
            throw new InvalidOperationException(
                "Delivery attempt has already been completed.");
    }
}