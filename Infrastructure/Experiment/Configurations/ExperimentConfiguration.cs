using Domain.Experiment.Aggregates;
using Domain.Experiment.ValueObjects;

namespace Infrastructure.Experiment.Configurations;

public sealed class ExperimentConfiguration : IEntityTypeConfiguration<Domain.Experiment.Aggregates.Experiment>
{
    public void Configure(EntityTypeBuilder<Domain.Experiment.Aggregates.Experiment> builder)
    {
        builder.ToTable("Experiments");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.Key)
            .HasConversion(v => v.Value, v => ExperimentKey.Create(v))
            .HasMaxLength(64)
            .IsRequired();

        builder.Property(e => e.Name).HasMaxLength(120).IsRequired();
        builder.Property(e => e.Description).HasMaxLength(500);
        builder.Property(e => e.PrimaryMetric).HasMaxLength(64).IsRequired();
        builder.Property(e => e.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(e => e.TrafficAllocation).IsRequired();
        builder.Property(e => e.StartAt);
        builder.Property(e => e.EndAt);
        builder.Property(e => e.CreatedAt).IsRequired();
        builder.Property(e => e.UpdatedAt).IsRequired();

        builder.Property<uint>("xmin")
            .HasColumnName("xmin")
            .HasColumnType("xid")
            .ValueGeneratedOnAddOrUpdate()
            .IsConcurrencyToken();

        builder.HasIndex(e => e.Key).IsUnique();
        builder.HasIndex(e => new { e.Status, e.StartAt, e.EndAt });

        builder.OwnsMany(e => e.Variants, variants =>
        {
            variants.ToTable("ExperimentVariants");
            variants.WithOwner().HasForeignKey("ExperimentId");
            variants.Property(v => v.Key).HasMaxLength(32).IsRequired();
            variants.Property(v => v.Weight).IsRequired();
            variants.HasKey("ExperimentId", "Key");
        });

        builder.Navigation(e => e.Variants).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
