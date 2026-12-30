using EventFlow.Domain.Entities;
using EventFlow.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventFlow.Infrastructure.Persistence.Configurations;

public sealed class DeliveryReplayConfiguration : IEntityTypeConfiguration<DeliveryReplay>
{
    public void Configure(EntityTypeBuilder<DeliveryReplay> builder)
    {
        builder.ToTable("delivery_replays");
        builder.HasKey(replay => new { replay.DeliveryId, replay.AttemptsBeforeReplay });
        builder.Property(replay => replay.DeliveryId)
            .HasConversion(id => id.Value, value => DeliveryId.From(value));
        builder.Property(replay => replay.TenantId)
            .HasConversion(id => id.Value, value => TenantId.From(value));
        builder.Property(replay => replay.RequestedByKeyId).IsRequired();
        builder.Property(replay => replay.RequestedAt);
    }
}
