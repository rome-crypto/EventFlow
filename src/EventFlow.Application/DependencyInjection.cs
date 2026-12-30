using EventFlow.Application.Abstractions;
using EventFlow.Application.Abstractions.Persistence;
using EventFlow.Application.Features.Deliveries.Commands.ProcessDelivery;
using EventFlow.Application.Features.Deliveries.Commands.ReplayDelivery;
using EventFlow.Application.Features.Deliveries.Queries.GetDelivery;
using EventFlow.Application.Features.Deliveries.Queries.GetDeliveryAttempts;
using EventFlow.Application.Features.Deliveries.Queries.ListDeliveries;
using EventFlow.Application.Features.Endpoints.Commands.ActivateEndpoint;
using EventFlow.Application.Features.Endpoints.Commands.DeactivateEndpoint;
using EventFlow.Application.Features.Endpoints.Commands.DeleteEndpoint;
using EventFlow.Application.Features.Endpoints.Commands.RegisterEndpoint;
using EventFlow.Application.Features.Endpoints.Commands.UpdateEndpoint;
using EventFlow.Application.Features.Endpoints.Queries.GetEndpoint;
using EventFlow.Application.Features.Endpoints.Queries.ListEndpoints;
using EventFlow.Application.Features.Events.Commands.PublishEvent;
using EventFlow.Application.Features.Events.Queries.GetEvent;
using EventFlow.Application.Features.Tenants.Commands.CreateTenant;
using EventFlow.Application.Features.Tenants.Queries.GetTenant;
using EventFlow.Domain.ValueObjects;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace EventFlow.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.TryAddSingleton(TimeProvider.System);
        services.AddScoped<CreateTenantHandler>();
        services.AddScoped<GetTenantHandler>();
        services.AddScoped<RegisterEndpointHandler>();
        services.AddScoped<UpdateEndpointHandler>();
        services.AddScoped<ActivateEndpointHandler>();
        services.AddScoped<DeactivateEndpointHandler>();
        services.AddScoped<DeleteEndpointHandler>();
        services.AddScoped<GetEndpointHandler>();
        services.AddScoped<ListEndpointsHandler>();
        services.AddScoped<PublishEventHandler>();
        services.AddScoped<GetEventHandler>();
        services.AddScoped<GetDeliveryHandler>();
        services.AddScoped<GetDeliveryAttemptsHandler>();
        services.AddScoped<ListDeliveriesHandler>();
        services.AddScoped<ReplayDeliveryHandler>();
        return services;
    }

    public static IServiceCollection AddDeliveryProcessing(
        this IServiceCollection services, RetryPolicy retryPolicy, TimeSpan leaseDuration)
    {
        ArgumentNullException.ThrowIfNull(retryPolicy);
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(leaseDuration, TimeSpan.Zero);
        services.AddScoped(provider => new ProcessDeliveryHandler(
            provider.GetRequiredService<IDeliveryProcessingStore>(),
            provider.GetRequiredService<IWebhookSender>(),
            provider.GetRequiredService<TimeProvider>(),
            retryPolicy, leaseDuration,
            provider.GetService<ILogger<ProcessDeliveryHandler>>()));
        return services;
    }
}
