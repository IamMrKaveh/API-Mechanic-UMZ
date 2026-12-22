using Domain.Experiment.Entities;

namespace Infrastructure.Experiment.Configurations;

public sealed class ExperimentExposureConfiguration : IEntityTypeConfiguration<ExperimentExposure>
{
    public void Configure(EntityTypeBuilder<ExperimentExposure> builder)
    {
        builder.ToTable("ExperimentExposures");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.SubjectKey).HasMaxLength(160).IsRequired();
        builder.Property(e => e.VariantKey).HasMaxLength(32).IsRequired();
        builder.Property(e => e.ExposedAt).IsRequired();

        builder.HasIndex(e => new { e.ExperimentId, e.SubjectKey }).IsUnique();
        builder.HasIndex(e => new { e.ExperimentId, e.VariantKey });
    }
}
