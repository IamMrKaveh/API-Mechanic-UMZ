using Domain.Review.Entities;
using Domain.Review.ValueObjects;

namespace Infrastructure.Review.Configurations;

public sealed class ReviewMediaConfiguration : IEntityTypeConfiguration<ReviewMedia>
{
    public void Configure(EntityTypeBuilder<ReviewMedia> builder)
    {
        builder.ToTable("ReviewMedias");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.ReviewId).HasConversion(id => id.Value, v => ReviewId.From(v)).IsRequired();
        builder.Property(e => e.MediaId).HasConversion(id => id.Value, v => Domain.Media.ValueObjects.MediaId.From(v)).IsRequired();
        builder.Property(e => e.SortOrder).IsRequired();
        builder.Property(e => e.CreatedAt).IsRequired();

        builder.HasOne<Domain.Media.Aggregates.Media>()
            .WithMany()
            .HasForeignKey(e => e.MediaId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(e => new { e.ReviewId, e.MediaId }).IsUnique();
        builder.HasIndex(e => e.MediaId);
    }
}
