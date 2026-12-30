using EventFlow.Application.Abstractions.Persistence;
using EventFlow.Domain.Entities;
using EventFlow.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventFlow.Infrastructure.Persistence.Configurations;

public sealed class DeliveryOutboxConfiguration : IEntityTypeConfiguration<DeliveryOutboxMessage>
{
    public void Configure(EntityTypeBuilder<DeliveryOutboxMessage> builder)
    {
        builder.ToTable("delivery_outbox");
        builder.HasKey(message => message.DeliveryId);
        builder.Property(message => message.DeliveryId)
            .HasConversion(id => id.Value, value => DeliveryId.From(value))
            .ValueGeneratedNever();
        builder.Property(message => message.TenantId)
            .HasConversion(id => id.Value, value => TenantId.From(value));
        builder.Property(message => message.CreatedAt);

        builder.HasOne<Delivery>()
            .WithOne()
            .HasForeignKey<DeliveryOutboxMessage>(message => new { message.DeliveryId, message.TenantId })
            .HasPrincipalKey<Delivery>(delivery => new { delivery.Id, delivery.TenantId })
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(message => new { message.CreatedAt, message.DeliveryId })
            .HasFilter("\"PublishedAt\" IS NULL");
    }
}
