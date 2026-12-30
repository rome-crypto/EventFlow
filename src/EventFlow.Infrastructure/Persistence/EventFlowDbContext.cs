
using EventFlow.Application.Abstractions.Persistence;
using EventFlow.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace EventFlow.Infrastructure.Persistence;

public sealed class EventFlowDbContext(
    DbContextOptions<EventFlowDbContext> options)
    : DbContext(options)
{
    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<Event> Events => Set<Event>();
    public DbSet<Endpoint> Endpoints => Set<Endpoint>();
    public DbSet<Delivery> Deliveries => Set<Delivery>();
    public DbSet<DeliveryOutboxMessage> DeliveryOutbox => Set<DeliveryOutboxMessage>();
    public DbSet<PublicationKey> PublicationKeys => Set<PublicationKey>();
    public DbSet<DeliveryAttempt> DeliveryAttempts =>
        Set<DeliveryAttempt>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.ApplyConfigurationsFromAssembly(
            typeof(EventFlowDbContext).Assembly);
    }
}
