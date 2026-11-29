
using EventFlow.Domain.Entities;
using EventFlow.Domain.Enums;
using EventFlow.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventFlow.Infrastructure.Persistence.Configurations;

public sealed class DeliveryAttemptConfiguration
    : IEntityTypeConfiguration<DeliveryAttempt>
{
    public void Configure(EntityTypeBuilder<DeliveryAttempt> builder)
    {
        builder.ToTable("delivery_attempts");

        builder.HasKey(x => x.Id);

        builder.Property(x => x.Id)
            .HasConversion(
                id => id.Value,
                value => DeliveryAttemptId.From(value))
            .ValueGeneratedNever();

        builder.Property(x => x.DeliveryId)
            .HasConversion(
                id => id.Value,
                value => DeliveryId.From(value))
            .IsRequired();

        builder.Property(x => x.AttemptNumber)
            .IsRequired();

        builder.Property(x => x.Status)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(x => x.StartedAt)
            .IsRequired();

        builder.Property(x => x.CompletedAt);

        builder.Property(x => x.HttpStatusCode);

        builder.Property(x => x.ErrorMessage)
            .HasMaxLength(4000);

        builder.Property(x => x.Duration)
            .HasColumnType("interval");

        builder.HasIndex(x => new { x.DeliveryId, x.AttemptNumber })
            .IsUnique();
    }
}
