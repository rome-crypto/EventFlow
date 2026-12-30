using EventFlow.Application;
using EventFlow.Application.Abstractions;
using EventFlow.Domain.ValueObjects;
using EventFlow.Infrastructure;
using EventFlow.Infrastructure.Persistence.Repositories;
using RabbitMQ.Client;

namespace EventFlow.Worker;

public static class DeliveryServices
{
    public static IServiceCollection AddEventFlowDelivery(
        this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("EventFlow");
        if (string.IsNullOrWhiteSpace(connectionString))
            throw new InvalidOperationException("Set ConnectionStrings__EventFlow for the delivery worker.");

        if (!Uri.TryCreate(configuration["RabbitMq:Uri"], UriKind.Absolute, out var brokerUri) ||
            brokerUri.Scheme is not ("amqp" or "amqps"))
        {
            throw new InvalidOperationException("Set RabbitMq__Uri to an AMQP or AMQPS URI.");
        }

        var timeout = TimeSpan.FromSeconds(configuration.GetValue("Webhook:TimeoutSeconds", 10));
        var lease = TimeSpan.FromSeconds(configuration.GetValue("Webhook:LeaseSeconds", 30));
        if (timeout <= TimeSpan.Zero || lease - timeout < TimeSpan.FromSeconds(5))
            throw new InvalidOperationException("Webhook lease must exceed a positive timeout by at least five seconds.");

        var retry = RetryPolicy.Create(
            configuration.GetValue("Webhook:MaxAttempts", 5),
            TimeSpan.FromSeconds(configuration.GetValue("Webhook:InitialRetrySeconds", 2)),
            TimeSpan.FromSeconds(configuration.GetValue("Webhook:MaxRetrySeconds", 60)),
            2);

        var factory = new ConnectionFactory
        {
            Uri = brokerUri,
            AutomaticRecoveryEnabled = false,
            RequestedConnectionTimeout = TimeSpan.FromSeconds(5),
            ContinuationTimeout = TimeSpan.FromSeconds(5)
        };
        services.AddSingleton(factory);
        services.AddSingleton(new DeliveryTiming(lease));
        var receivers = WebhookReceiver.Load(configuration.GetSection("Webhook:Receivers"));
        services.AddSingleton<IReadOnlyDictionary<(Guid TenantId, Guid EndpointId), WebhookReceiver>>(receivers);
        services.AddSingleton<IWebhookSender>(provider =>
            new HttpWebhookSender(receivers, timeout, provider.GetRequiredService<TimeProvider>()));
        services.AddApplication();
        services.AddInfrastructure(connectionString);
        services.AddScoped<DeliveryProcessingStore>();
        services.AddDeliveryProcessing(retry, lease);
        services.AddMetrics();
        services.AddSingleton<WorkerMetrics>();
        services.AddHostedService<Worker>();
        return services;
    }

    internal sealed record DeliveryTiming(TimeSpan Lease);
}
