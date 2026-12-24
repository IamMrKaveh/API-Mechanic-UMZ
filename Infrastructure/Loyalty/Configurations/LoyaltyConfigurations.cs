using Domain.Loyalty.Aggregates;
using Domain.Loyalty.Entities;

namespace Infrastructure.Loyalty.Configurations;

public sealed class LoyaltyEntryConfiguration : IEntityTypeConfiguration<LoyaltyEntry>
{
    public void Configure(EntityTypeBuilder<LoyaltyEntry> builder)
    {
        builder.ToTable("LoyaltyEntries");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.UserId).IsRequired();
        builder.Property(e => e.Reason).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(e => e.Bucket).HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(e => e.Reference).HasMaxLength(120).IsRequired();
        builder.Property(e => e.Points).IsRequired();
        builder.Property(e => e.Note).HasMaxLength(500);
        builder.Property(e => e.CreatedAt).IsRequired();
        builder.Property(e => e.ExpiresAt);

        builder.HasIndex(e => new { e.Reason, e.Reference }).IsUnique();
        builder.HasIndex(e => e.UserId);
        builder.HasIndex(e => e.OrderId);
        builder.HasIndex(e => new { e.UserId, e.Bucket, e.ExpiresAt });
    }
}

public sealed class LoyaltyTierConfiguration : IEntityTypeConfiguration<LoyaltyTier>
{
    public void Configure(EntityTypeBuilder<LoyaltyTier> builder)
    {
        builder.ToTable("LoyaltyTiers");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.Name).HasMaxLength(120).IsRequired();
        builder.Property(e => e.MinSpend).HasPrecision(18, 2).IsRequired();
        builder.Property(e => e.EarnMultiplier).HasPrecision(18, 4).IsRequired();
        builder.Property(e => e.FreeShipping).IsRequired();
        builder.Property(e => e.EarlyCampaignAccessHours).IsRequired();
        builder.Property(e => e.IsActive).IsRequired();
        builder.Property(e => e.CreatedAt).IsRequired();
        builder.Property(e => e.UpdatedAt).IsRequired();

        builder.HasIndex(e => e.Name).IsUnique();
        builder.HasIndex(e => e.MinSpend);
    }
}
