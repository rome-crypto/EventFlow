
using EventFlow.Domain.Entities;
using EventFlow.Domain.Enums;
using EventFlow.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventFlow.Infrastructure.Persistence.Configurations;

public sealed class DeliveryConfiguration
    : IEntityTypeConfiguration<Delivery>
{
    public void Configure(EntityTypeBuilder<Delivery> builder)
    {
        builder.ToTable("deliveries");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasConversion(
                id => id.Value,
                value => DeliveryId.From(value))
            .ValueGeneratedNever();

        builder.Property(x => x.TenantId)
            .HasConversion(
                id => id.Value,
                value => TenantId.From(value))
            .IsRequired();

        builder.Property(x => x.EventId)
            .HasConversion(
                id => id.Value,
                value => EventId.From(value))
            .IsRequired();

        builder.Property(x => x.EndpointId)
            .HasConversion(
                id => id.Value,
                value => EndpointId.From(value))
            .IsRequired();

        builder.Property(x => x.Status)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(x => x.AttemptCount)
            .IsRequired();

        builder.Property(x => x.CreatedAt)
            .IsRequired();

        builder.Property(x => x.NextAttemptAt);

        builder.Property(x => x.CompletedAt);

        builder.Property(x => x.LastError)
            .HasMaxLength(4000);

        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(x => x.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        // Delivery и Event обязаны принадлежать одному Tenant.
        builder.HasOne<EventFlow.Domain.Entities.Event>()
            .WithMany()
            .HasForeignKey(x => new { x.EventId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId })
            .OnDelete(DeleteBehavior.Restrict);

        // Delivery и Endpoint обязаны принадлежать одному Tenant.
        builder.HasOne<Endpoint>()
            .WithMany()
            .HasForeignKey(x => new { x.EndpointId, x.TenantId })
            .HasPrincipalKey(x => new { x.Id, x.TenantId })
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasMany(x => x.Attempts)
            .WithOne()
            .HasForeignKey(x => x.DeliveryId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(x => x.Attempts)
            .HasField("_attempts")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasMany(x => x.Replays)
            .WithOne()
            .HasForeignKey(replay => new { replay.DeliveryId, replay.TenantId })
            .HasPrincipalKey(delivery => new { delivery.Id, delivery.TenantId })
            .OnDelete(DeleteBehavior.Restrict);

        builder.Navigation(x => x.Replays)
            .HasField("_replays")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(x => new { x.TenantId, x.Status });

        builder.HasIndex(x => new { x.Status, x.NextAttemptAt });

        builder.HasIndex(x => new { x.TenantId, x.CreatedAt });

        builder.Ignore(x => x.DomainEvents);
    }
}
