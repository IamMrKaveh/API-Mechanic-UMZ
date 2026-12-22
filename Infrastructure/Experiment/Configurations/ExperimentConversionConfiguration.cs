using Domain.Experiment.Entities;

namespace Infrastructure.Experiment.Configurations;

public sealed class ExperimentConversionConfiguration : IEntityTypeConfiguration<ExperimentConversion>
{
    public void Configure(EntityTypeBuilder<ExperimentConversion> builder)
    {
        builder.ToTable("ExperimentConversions");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.SubjectKey).HasMaxLength(160).IsRequired();
        builder.Property(e => e.VariantKey).HasMaxLength(32).IsRequired();
        builder.Property(e => e.Revenue).HasPrecision(18, 2).IsRequired();
        builder.Property(e => e.ConvertedAt).IsRequired();

        builder.HasIndex(e => new { e.ExperimentId, e.OrderId }).IsUnique();
        builder.HasIndex(e => new { e.ExperimentId, e.VariantKey });
    }
}
