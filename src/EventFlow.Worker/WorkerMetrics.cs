using System.Diagnostics.Metrics;
using EventFlow.Application.Features.Deliveries.Commands.ProcessDelivery;

namespace EventFlow.Worker;

internal sealed class WorkerMetrics
{
    private readonly Counter<long> published;
    private readonly Counter<long> processing;
    private readonly Counter<long> errors;

    public WorkerMetrics(IMeterFactory meters)
    {
        var meter = meters.Create("EventFlow.Worker");
        published = meter.CreateCounter<long>("eventflow.outbox.published",
            description: "Outbox rows marked published after a broker confirmation.");
        processing = meter.CreateCounter<long>("eventflow.delivery.processing",
            description: "Committed outcomes from the delivery handler.");
        errors = meter.CreateCounter<long>("eventflow.worker.errors",
            description: "Recoverable errors caught by a Worker loop.");
    }

    public void RecordPublished() => published.Add(1);

    public void RecordProcessing(ProcessingOutcome outcome) =>
        processing.Add(1, new KeyValuePair<string, object?>("outcome", outcome.ToString()));

    public void RecordRecoverableError(string loop) =>
        errors.Add(1, new KeyValuePair<string, object?>("loop", loop));
}
