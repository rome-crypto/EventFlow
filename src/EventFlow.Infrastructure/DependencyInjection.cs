using EventFlow.Application.Abstractions.Persistence;
using EventFlow.Infrastructure.Persistence;
using EventFlow.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace EventFlow.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        return services.AddInfrastructure(_ => connectionString);
    }

    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        Func<IServiceProvider, string> connectionString)
    {
        services.AddDbContext<EventFlowDbContext>((provider, options) =>
        {
            options.UseNpgsql(
                connectionString(provider),
                npgsqlOptions =>
                {
                    npgsqlOptions.MigrationsAssembly(
                        typeof(EventFlowDbContext).Assembly.FullName);
                });
        });

        services.AddScoped<ITenantRepository, TenantRepository>();
        services.AddScoped<IEventRepository, EventRepository>();
        services.AddScoped<IEndpointRepository, EndpointRepository>();
        services.AddScoped<IDeliveryRepository, DeliveryRepository>();
        services.AddScoped<IDeliveryOutbox, DeliveryOutbox>();
        services.AddScoped<IPublicationKeys, PublicationKeys>();
        services.AddScoped<IDeliveryProcessingStore, DeliveryProcessingStore>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();

        return services;
    }
}
