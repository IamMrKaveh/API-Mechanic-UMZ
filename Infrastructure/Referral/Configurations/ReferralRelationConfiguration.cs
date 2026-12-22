using Domain.Order.ValueObjects;
using Domain.Referral.Aggregates;
using Domain.User.ValueObjects;

namespace Infrastructure.Referral.Configurations;

public sealed class ReferralRelationConfiguration : IEntityTypeConfiguration<ReferralRelation>
{
    public void Configure(EntityTypeBuilder<ReferralRelation> builder)
    {
        builder.ToTable("ReferralRelations");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.ReferralCode).HasMaxLength(16).IsRequired();
        builder.Property(e => e.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(e => e.QualifiedOrderId)
            .HasConversion(
                id => id == null ? (Guid?)null : id.Value,
                value => value.HasValue ? OrderId.From(value.Value) : null);
        builder.Property(e => e.HoldReason).HasMaxLength(200);
        builder.Property(e => e.RewardAmount).HasPrecision(18, 2);
        builder.Property(e => e.RefereeRewardAmount).HasPrecision(18, 2);
        builder.Property(e => e.CreatedAt).IsRequired();
        builder.Property(e => e.UpdatedAt);

        builder.HasOne<Domain.User.Aggregates.User>()
            .WithMany()
            .HasForeignKey(e => e.ReferrerUserId)
            .OnDelete(DeleteBehavior.Cascade);
        builder.HasOne<Domain.User.Aggregates.User>()
            .WithMany()
            .HasForeignKey(e => e.RefereeUserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasIndex(e => e.RefereeUserId).IsUnique();
        builder.HasIndex(e => e.QualifiedOrderId)
            .IsUnique()
            .HasFilter("\"QualifiedOrderId\" IS NOT NULL");
        builder.HasIndex(e => new { e.ReferrerUserId, e.Status, e.RewardedAt });
        builder.HasIndex(e => new { e.ReferrerUserId, e.CreatedAt });
    }
}
