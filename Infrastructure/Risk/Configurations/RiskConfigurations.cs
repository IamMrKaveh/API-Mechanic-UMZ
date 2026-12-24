using Domain.Risk.Aggregates;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Infrastructure.Risk.Configurations;

public sealed class OrderRiskAssessmentConfiguration : IEntityTypeConfiguration<OrderRiskAssessment>
{
    public void Configure(EntityTypeBuilder<OrderRiskAssessment> builder)
    {
        builder.ToTable("OrderRiskAssessments");
        builder.HasKey(a => a.Id);
        builder.Property(a => a.Id).ValueGeneratedNever();

        builder.Property(a => a.OrderId).IsRequired();
        builder.Property(a => a.UserId).IsRequired();
        builder.Property(a => a.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(a => a.Score).IsRequired();
        builder.Property(a => a.RuleScore).IsRequired();
        builder.Property(a => a.ModelScore);
        builder.Property(a => a.ModelVersion).HasMaxLength(64).IsRequired();
        builder.Property(a => a.ShadowModelVersion).HasMaxLength(64);
        builder.Property(a => a.FeatureVector).HasMaxLength(500).IsRequired();
        builder.Property(a => a.AttemptCount).IsRequired();
        builder.Property(a => a.LastError).HasMaxLength(500);
        builder.Property(a => a.ReviewedBy);
        builder.Property(a => a.ReviewReason).HasMaxLength(500);
        builder.Property(a => a.ReviewedAt);
        builder.Property(a => a.CreatedAt).IsRequired();
        builder.Property(a => a.UpdatedAt).IsRequired();

        builder.OwnsMany(a => a.Factors, factors =>
        {
            factors.ToTable("OrderRiskFactors");
            factors.WithOwner().HasForeignKey("OrderRiskAssessmentId");
            factors.Property(f => f.Code).HasMaxLength(64).IsRequired();
            factors.Property(f => f.Label).HasMaxLength(150).IsRequired();
            factors.Property(f => f.Points).IsRequired();
            factors.Property(f => f.Description).HasMaxLength(500).IsRequired();
            factors.HasKey("OrderRiskAssessmentId", "Code");
        });

        builder.Navigation(a => a.Factors)
            .HasField("_factors")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(a => a.OrderId).IsUnique();
        builder.HasIndex(a => a.Status);
        builder.HasIndex(a => new { a.Status, a.CreatedAt });
        builder.HasIndex(a => a.CreatedAt);
    }
}

public sealed class RiskSettingsConfiguration : IEntityTypeConfiguration<RiskSettings>
{
    public void Configure(EntityTypeBuilder<RiskSettings> builder)
    {
        builder.ToTable("RiskSettings");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();

        builder.Property(s => s.HoldThreshold).IsRequired();
        builder.Property(s => s.MinimumLabelledOutcomes).IsRequired();
        builder.Property(s => s.RetentionDays).IsRequired();
        builder.Property(s => s.ModelOperative).IsRequired();
        builder.Property(s => s.CreatedAt).IsRequired();
        builder.Property(s => s.UpdatedAt).IsRequired();
    }
}

public sealed class RiskModelConfiguration : IEntityTypeConfiguration<RiskModel>
{
    public void Configure(EntityTypeBuilder<RiskModel> builder)
    {
        builder.ToTable("RiskModels");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();

        builder.Property(m => m.VersionNumber).IsRequired();
        builder.Property(m => m.Intercept).HasPrecision(18, 4).IsRequired();
        builder.Property(m => m.Precision).HasPrecision(18, 4).IsRequired();
        builder.Property(m => m.Recall).HasPrecision(18, 4).IsRequired();
        builder.Property(m => m.SampleCount).IsRequired();
        builder.Property(m => m.FraudSampleCount).IsRequired();
        builder.Property(m => m.IsOperative).IsRequired();
        builder.Property(m => m.TrainedAt).IsRequired();
        builder.Property(m => m.PromotedAt);

        builder.OwnsMany(m => m.Coefficients, coefficients =>
        {
            coefficients.ToTable("RiskModelCoefficients");
            coefficients.WithOwner().HasForeignKey("RiskModelId");
            coefficients.Property(c => c.Feature).HasMaxLength(64).IsRequired();
            coefficients.Property(c => c.Weight).HasPrecision(18, 4).IsRequired();
            coefficients.HasKey("RiskModelId", "Feature");
        });

        builder.Navigation(m => m.Coefficients)
            .HasField("_coefficients")
            .UsePropertyAccessMode(PropertyAccessMode.Field);

        builder.HasIndex(m => m.VersionNumber).IsUnique();
        builder.HasIndex(m => m.IsOperative);
    }
}
