using EventFlow.Application;
using EventFlow.Application.Abstractions;
using EventFlow.Application.Features.Deliveries.Commands.ProcessDelivery;
using EventFlow.Application.Features.Deliveries.Queries.ListDeliveries;
using EventFlow.Application.Features.Endpoints.Commands.RegisterEndpoint;
using EventFlow.Application.Features.Events.Commands.PublishEvent;
using EventFlow.Application.Features.Tenants.Commands.CreateTenant;
using RetryPolicy = EventFlow.Domain.ValueObjects.RetryPolicy;
using EventFlow.Infrastructure.Tests.Integration.Fixtures;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace EventFlow.Infrastructure.Tests.Integration;

[Collection(PostgreSqlCollection.Name)]
public sealed class ApplicationCompositionTests(PostgreSqlFixture database)
{
    [Fact]
    public async Task ScopedHandlers_PublishAndProcessAcrossScopesWithoutLoggingSensitiveValues()
    {
        var services = new ServiceCollection();
        var log = new Log();
        services.AddLogging(builder => builder.AddProvider(log));
        services.AddApplication().AddInfrastructure(database.ConnectionString);
        services.AddScoped<IWebhookSender, Sender>();
        services.AddDeliveryProcessing(
            RetryPolicy.Create(2, TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(5), 2),
            TimeSpan.FromMinutes(1));
        await using var provider = services.BuildServiceProvider(
            new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });

        Guid tenantId;
        await using (var scope = provider.CreateAsyncScope())
        {
            var app = scope.ServiceProvider;
            var handlers = typeof(CreateTenantHandler).Assembly.ExportedTypes
                .Where(t => t.Name.EndsWith("Handler", StringComparison.Ordinal));
            foreach (var handler in handlers)
                Assert.Same(app.GetRequiredService(handler), app.GetRequiredService(handler));

            var tenant = await app.GetRequiredService<CreateTenantHandler>()
                .HandleAsync(new("composition"));
            tenantId = tenant.Value!.Id;
            var endpoint = await app.GetRequiredService<RegisterEndpointHandler>()
                .HandleAsync(new(tenantId, "https://example.com/hook?token=url-secret"));
            Assert.True(endpoint.IsSuccess);
            var published = await app.GetRequiredService<PublishEventHandler>()
                .HandleAsync(new(tenantId, "order.created", """{"value":"payload-secret"}"""));
            Assert.True(published.IsSuccess);
            Assert.Contains(log.Messages, line => line.Contains(published.Value!.Id.ToString()));
        }

        await using var worker = provider.CreateAsyncScope();
        var page = await worker.ServiceProvider.GetRequiredService<ListDeliveriesHandler>()
            .HandleAsync(new(tenantId));
        var delivery = Assert.Single(page.Value!);
        var processed = await worker.ServiceProvider.GetRequiredService<ProcessDeliveryHandler>()
            .HandleAsync(new(tenantId, delivery.Id));
        Assert.True(processed.IsSuccess);
        Assert.Equal(ProcessingOutcome.Succeeded, processed.Value);
        Assert.Contains(log.Messages, line => line.Contains(delivery.Id.ToString()));
        Assert.DoesNotContain(log.Messages, line => line.Contains("url-secret") || line.Contains("payload-secret"));
    }

    private sealed class Sender : IWebhookSender
    {
        public bool IsApproved(Guid tenantId, Guid endpointId, string url) => true;
        public Task<WebhookResponse> SendAsync(WebhookRequest request, CancellationToken cancellationToken) =>
            Task.FromResult(new WebhookResponse(204));
    }

    private sealed class Log : ILoggerProvider, ILogger
    {
        public List<string> Messages { get; } = [];
        public ILogger CreateLogger(string categoryName) => this;
        public bool IsEnabled(LogLevel logLevel) => true;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        void ILogger.Log<TState>(LogLevel level, EventId id, TState state,
            Exception? exception, Func<TState, Exception?, string> formatter) =>
            Messages.Add(formatter(state, exception));
        public void Dispose() { }
    }
}
