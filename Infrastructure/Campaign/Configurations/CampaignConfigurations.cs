using Domain.Campaign.Aggregates;
using Domain.Campaign.Entities;

namespace Infrastructure.Campaign.Configurations;

public sealed class CampaignConfiguration : IEntityTypeConfiguration<Domain.Campaign.Aggregates.Campaign>
{
    public void Configure(EntityTypeBuilder<Domain.Campaign.Aggregates.Campaign> builder)
    {
        builder.ToTable("Campaigns");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.Name).HasMaxLength(120).IsRequired();
        builder.Property(e => e.Description).HasMaxLength(500);
        builder.Property(e => e.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(e => e.DiscountType).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(e => e.DiscountValue).HasPrecision(18, 2).IsRequired();
        builder.Property(e => e.StartAt).IsRequired();
        builder.Property(e => e.EndAt).IsRequired();
        builder.Property(e => e.Priority).IsRequired();
        builder.Property(e => e.AllowDiscountCodes).IsRequired();
        builder.Property(e => e.CreatedAt).IsRequired();
        builder.Property(e => e.UpdatedAt).IsRequired();

        builder.Property<uint>("xmin")
            .HasColumnName("xmin")
            .HasColumnType("xid")
            .ValueGeneratedOnAddOrUpdate()
            .IsConcurrencyToken();

        builder.HasIndex(e => new { e.Status, e.StartAt, e.EndAt });

        builder.HasMany(e => e.Targets)
            .WithOne()
            .HasForeignKey(t => t.CampaignId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasMany(e => e.Quotas)
            .WithOne()
            .HasForeignKey(q => q.CampaignId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(e => e.Targets).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Navigation(e => e.Quotas).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public sealed class CampaignTargetConfiguration : IEntityTypeConfiguration<CampaignTarget>
{
    public void Configure(EntityTypeBuilder<CampaignTarget> builder)
    {
        builder.ToTable("CampaignTargets");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.TargetType).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(e => e.TargetId).IsRequired();

        builder.HasIndex(e => new { e.CampaignId, e.TargetType, e.TargetId }).IsUnique();
    }
}

public sealed class CampaignQuotaConfiguration : IEntityTypeConfiguration<CampaignQuota>
{
    public void Configure(EntityTypeBuilder<CampaignQuota> builder)
    {
        builder.ToTable("CampaignQuotas");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.Quota).IsRequired();
        builder.Property(e => e.Claimed).IsRequired();

        builder.HasIndex(e => new { e.CampaignId, e.VariantId }).IsUnique();
    }
}

public sealed class CampaignClaimConfiguration : IEntityTypeConfiguration<CampaignClaim>
{
    public void Configure(EntityTypeBuilder<CampaignClaim> builder)
    {
        builder.ToTable("CampaignClaims");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();
        builder.Property(e => e.Quantity).IsRequired();
        builder.Property(e => e.ClaimedAt).IsRequired();

        builder.HasIndex(e => new { e.CampaignId, e.OrderId, e.VariantId }).IsUnique();
        builder.HasIndex(e => new { e.CampaignId, e.UserId });
    }
}
