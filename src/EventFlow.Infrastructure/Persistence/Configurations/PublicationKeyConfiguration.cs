using EventFlow.Application.Abstractions.Persistence;
using EventFlow.Application.Features.Events.Commands.PublishEvent;
using EventFlow.Domain.Entities;
using EventFlow.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace EventFlow.Infrastructure.Persistence.Configurations;

public sealed class PublicationKeyConfiguration : IEntityTypeConfiguration<PublicationKey>
{
    public void Configure(EntityTypeBuilder<PublicationKey> builder)
    {
        builder.ToTable("publication_keys");
        builder.HasKey(publication => new { publication.TenantId, publication.Key });
        builder.Property(publication => publication.TenantId)
            .HasConversion(id => id.Value, value => TenantId.From(value));
        builder.Property(publication => publication.Key)
            .HasMaxLength(PublishEventHandler.MaxIdempotencyKeyLength)
            .UseCollation("C");
        builder.Property(publication => publication.EventId)
            .HasConversion(id => id.Value, value => EventId.From(value));
        builder.Property(publication => publication.RequestHash).IsRequired();

        builder.HasOne<Event>().WithMany()
            .HasForeignKey(publication => new { publication.EventId, publication.TenantId })
            .HasPrincipalKey(@event => new { @event.Id, @event.TenantId })
            .OnDelete(DeleteBehavior.Restrict);
    }
}
