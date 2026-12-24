using Domain.Pricing.Aggregates;

namespace Infrastructure.Pricing.Configurations;

public sealed class PriceSuggestionConfiguration : IEntityTypeConfiguration<PriceSuggestion>
{
    public void Configure(EntityTypeBuilder<PriceSuggestion> builder)
    {
        builder.ToTable("PriceSuggestions");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();

        builder.Property(s => s.VariantId).IsRequired();
        builder.Property(s => s.CurrentPrice).HasPrecision(18, 2).IsRequired();
        builder.Property(s => s.SuggestedPrice).HasPrecision(18, 2).IsRequired();
        builder.Property(s => s.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(s => s.Explanation).HasMaxLength(1000).IsRequired();
        builder.Property(s => s.AverageDailySales).HasPrecision(18, 4).IsRequired();
        builder.Property(s => s.StockCoverDays).HasPrecision(18, 2).IsRequired();
        builder.Property(s => s.SalesWindowDays).IsRequired();
        builder.Property(s => s.UnitCost).HasPrecision(18, 2);
        builder.Property(s => s.CampaignId);
        builder.Property(s => s.RejectionReason).HasMaxLength(500);
        builder.Property(s => s.CreatedAt).IsRequired();
        builder.Property(s => s.DecidedAt);
        builder.Property(s => s.DecidedBy);

        builder.HasIndex(s => new { s.VariantId, s.Status });
        builder.HasIndex(s => s.Status);
    }
}
