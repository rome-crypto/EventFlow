using EventFlow.Application.Abstractions;
using EventFlow.Application.Abstractions.Persistence;
using EventFlow.Application.Common;
using EventFlow.Domain.Entities;
using EventFlow.Domain.Enums;
using EventFlow.Domain.ValueObjects;
using Microsoft.Extensions.Logging;

namespace EventFlow.Application.Features.Deliveries.Commands.ProcessDelivery;

public sealed record ProcessDeliveryCommand(Guid TenantId, Guid DeliveryId);

public enum ProcessingOutcome
{
    Succeeded, RetryScheduled, DeadLetter, NotDue, Busy, AlreadyCompleted,
    EndpointUnavailable, ReceiverNotApproved, Superseded
}

public sealed class ProcessDeliveryHandler(
    IDeliveryProcessingStore store,
    IWebhookSender sender,
    TimeProvider clock,
    RetryPolicy retryPolicy,
    TimeSpan leaseDuration,
    ILogger<ProcessDeliveryHandler>? logger = null)
{
    private readonly TimeSpan _lease = leaseDuration > TimeSpan.Zero
        ? leaseDuration : throw new ArgumentOutOfRangeException(nameof(leaseDuration));

    // Discovery is advisory. HandleAsync rechecks eligibility under the row lock.
    public async Task<IReadOnlyList<ProcessDeliveryCommand>> FindDueAsync(
        Guid tenantId, int limit, CancellationToken cancellationToken = default)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);
        var now = clock.GetUtcNow();
        var ids = await store.FindDueAsync(
            TenantId.From(tenantId), now, now - _lease, limit, cancellationToken);
        return ids.Select(id => new ProcessDeliveryCommand(tenantId, id.Value)).ToArray();
    }

    public async Task<ApplicationResult<ProcessingOutcome>> HandleAsync(
        ProcessDeliveryCommand command, CancellationToken cancellationToken = default)
    {
        if (command.TenantId == Guid.Empty || command.DeliveryId == Guid.Empty)
            return ApplicationResult<ProcessingOutcome>.Failure(
                ErrorCodes.Validation, "TenantId and DeliveryId cannot be empty.");

        var tenant = TenantId.From(command.TenantId);
        var id = DeliveryId.From(command.DeliveryId);
        var claim = await store.WithLockAsync(tenant, id, ClaimAsync, cancellationToken);
        if (claim is null)
            return ApplicationResult<ProcessingOutcome>.Failure(
                ErrorCodes.DeliveryNotFound, "Delivery was not found.");
        if (claim is Skipped skipped)
            return Report(command, skipped.Outcome);

        var reserved = (Reserved)claim;
        var response = await SendAsync(reserved.Request, cancellationToken);
        var outcome = await store.WithLockAsync(tenant, id,
            (delivery, _, _, _) => Task.FromResult(Complete(delivery, reserved.AttemptId, response)),
            cancellationToken);
        return Report(command, outcome);
    }

    private ApplicationResult<ProcessingOutcome> Report(
        ProcessDeliveryCommand command, ProcessingOutcome outcome)
    {
        logger?.Log(outcome is ProcessingOutcome.DeadLetter or ProcessingOutcome.ReceiverNotApproved
                ? LogLevel.Warning : LogLevel.Information,
            "Processing delivery {DeliveryId} for tenant {TenantId}: {Outcome}",
            command.DeliveryId, command.TenantId, outcome);
        return ApplicationResult<ProcessingOutcome>.Success(outcome);
    }

    private async Task<Claim?> ClaimAsync(Delivery? delivery, IEventRepository events,
        IEndpointRepository endpoints, CancellationToken token)
    {
        if (delivery is null)
            return null;

        var now = clock.GetUtcNow();
        switch (delivery.Status)
        {
            case DeliveryStatus.InProgress:
                var current = delivery.Attempts.Single(a => a.AttemptNumber == delivery.AttemptCount);
                if (now - current.StartedAt < _lease)
                    return new Skipped(ProcessingOutcome.Busy);
                delivery.HandleTimedOutAttempt(current.Id, now, retryPolicy, "Processing lease expired.");
                return new Skipped(Outcome(delivery));
            case DeliveryStatus.RetryScheduled when delivery.NextAttemptAt is not { } due || now < due:
                return new Skipped(ProcessingOutcome.NotDue);
            case DeliveryStatus.Succeeded or DeliveryStatus.DeadLetter:
                return new Skipped(ProcessingOutcome.AlreadyCompleted);
        }

        var endpoint = await endpoints.GetByIdAsync(delivery.TenantId, delivery.EndpointId, token);
        if (endpoint is not { IsActive: true, IsDeleted: false })
            return new Skipped(ProcessingOutcome.EndpointUnavailable);
        if (!sender.IsApproved(delivery.TenantId.Value, endpoint.Id.Value, endpoint.Url.Value))
            return new Skipped(ProcessingOutcome.ReceiverNotApproved);

        var message = await events.GetByIdAsync(delivery.TenantId, delivery.EventId, token)
            ?? throw new InvalidOperationException("Delivery references a missing event.");
        var attempt = delivery.StartAttempt(clock.GetUtcNow());
        return new Reserved(attempt.Id, new WebhookRequest(
            delivery.TenantId.Value, endpoint.Id.Value, delivery.Id.Value, attempt.Id.Value,
            endpoint.Url.Value, message.Payload.Json));
    }

    private async Task<Response> SendAsync(WebhookRequest request, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        try
        {
            return new Response(await sender.SendAsync(request, token), false);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            return new Response(null, true);
        }
        catch (TimeoutException)
        {
            return new Response(null, true);
        }
        catch (HttpRequestException)
        {
            return new Response(null, false);
        }
    }

    private ProcessingOutcome Complete(Delivery? delivery, DeliveryAttemptId attemptId, Response response)
    {
        if (delivery?.Status != DeliveryStatus.InProgress ||
            !delivery.Attempts.Any(a => a.Id == attemptId && a.AttemptNumber == delivery.AttemptCount))
            return ProcessingOutcome.Superseded;

        var now = clock.GetUtcNow();
        var status = response.Http?.StatusCode;
        if (response.TimedOut)
            delivery.HandleTimedOutAttempt(attemptId, now, retryPolicy);
        else if (status is >= 200 and < 300)
            delivery.MarkAttemptSucceeded(attemptId, now, status.Value);
        else
            delivery.HandleFailedAttempt(attemptId, now, retryPolicy,
                status is null ? "Webhook transport failed." : "Webhook returned non-success status.",
                status, status is 429 or 503 ? response.Http?.RetryAfter : null);
        return Outcome(delivery);
    }

    private static ProcessingOutcome Outcome(Delivery delivery) => delivery.Status switch
    {
        DeliveryStatus.Succeeded => ProcessingOutcome.Succeeded,
        DeliveryStatus.RetryScheduled => ProcessingOutcome.RetryScheduled,
        DeliveryStatus.DeadLetter => ProcessingOutcome.DeadLetter,
        _ => throw new InvalidOperationException("Unexpected delivery state after attempt.")
    };

    private abstract record Claim;
    private sealed record Skipped(ProcessingOutcome Outcome) : Claim;
    private sealed record Reserved(DeliveryAttemptId AttemptId, WebhookRequest Request) : Claim;
    private sealed record Response(WebhookResponse? Http, bool TimedOut);
}
