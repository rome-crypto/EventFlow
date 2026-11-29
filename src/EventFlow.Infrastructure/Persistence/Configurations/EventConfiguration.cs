
using EventFlow.Domain.Entities;
using EventFlow.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventFlow.Infrastructure.Persistence.Configurations;

public sealed class EventConfiguration
    : IEntityTypeConfiguration<EventFlow.Domain.Entities.Event>
{
    public void Configure(
        EntityTypeBuilder<EventFlow.Domain.Entities.Event> builder)
    {
        builder.ToTable("events");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasConversion(
                id => id.Value,
                value => EventId.From(value))
            .ValueGeneratedNever();

        builder.Property(x => x.TenantId)
            .HasConversion(
                id => id.Value,
                value => TenantId.From(value))
            .IsRequired();

        builder.Property(x => x.EventType)
            .HasConversion(
                value => value.Value,
                value => EventType.Create(value))
            .HasMaxLength(EventType.MaxLength)
            .IsRequired();

        builder.Property(x => x.Payload)
            .HasConversion(
                value => value.Json,
                value => DeliveryPayload.Create(value))
            .HasColumnType("jsonb")
            .IsRequired();

        builder.Property(x => x.OccurredAt)
            .IsRequired();

        builder.Property(x => x.CreatedAt)
            .IsRequired();

        builder.HasOne<Tenant>()
            .WithMany()
            .HasForeignKey(x => x.TenantId)
            .OnDelete(DeleteBehavior.Restrict);

        // Требуется для составного FK из Delivery.
        builder.HasAlternateKey(x => new { x.Id, x.TenantId });

        builder.HasIndex(x => new { x.TenantId, x.CreatedAt });

        builder.HasIndex(x => new { x.TenantId, x.EventType });

        builder.Ignore(x => x.DomainEvents);
    }
}
