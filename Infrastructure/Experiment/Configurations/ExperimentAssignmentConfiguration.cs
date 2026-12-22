using Domain.Experiment.Entities;

namespace Infrastructure.Experiment.Configurations;

public sealed class ExperimentAssignmentConfiguration : IEntityTypeConfiguration<ExperimentAssignment>
{
    public void Configure(EntityTypeBuilder<ExperimentAssignment> builder)
    {
        builder.ToTable("ExperimentAssignments");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.SubjectKey).HasMaxLength(160).IsRequired();
        builder.Property(e => e.VariantKey).HasMaxLength(32).IsRequired();
        builder.Property(e => e.GuestToken).HasMaxLength(128);
        builder.Property(e => e.AssignedAt).IsRequired();

        builder.HasIndex(e => new { e.ExperimentId, e.SubjectKey }).IsUnique();
        builder.HasIndex(e => e.GuestToken);
        builder.HasIndex(e => e.UserId);
    }
}
