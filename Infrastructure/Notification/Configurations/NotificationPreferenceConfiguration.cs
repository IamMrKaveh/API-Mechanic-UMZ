using Domain.Notification.ValueObjects;
using Domain.User.ValueObjects;

namespace Infrastructure.Notification.Configurations;

public sealed class NotificationPreferenceConfiguration
    : IEntityTypeConfiguration<Domain.Notification.Aggregates.NotificationPreference>
{
    public void Configure(
        EntityTypeBuilder<Domain.Notification.Aggregates.NotificationPreference> builder)
    {
        builder.ToTable("NotificationPreferences");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id);

        builder.Property(e => e.UserId)
            .IsRequired();

        builder.Property(e => e.SmsConsent).HasDefaultValue(false).IsRequired();
        builder.Property(e => e.EmailConsent).HasDefaultValue(true).IsRequired();
        builder.Property(e => e.WebPushConsent).HasDefaultValue(true).IsRequired();

        builder.Property(e => e.CreatedAt).IsRequired();

        builder.HasIndex(e => e.UserId).IsUnique();

        // The preferences belong to the user and disappear with it.
        builder.HasOne<Domain.User.Aggregates.User>()
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        // The disabled types are stored by name; the catalogue rebuilds the value
        // object, so renaming a type can never break an existing row.
        // A value comparer is required for collection properties with a
        // converter: without one EF cannot detect changes reliably and logs a
        // model-validation warning at startup.
        var disabledTypeNamesComparer = new ValueComparer<IReadOnlyCollection<string>>(
            (left, right) => left == right || (left != null && right != null && left.SequenceEqual(right)),
            values => values == null ? 0 : values.Aggregate(0, (hash, name) => HashCode.Combine(hash, name)),
            values => values == null
                ? (IReadOnlyCollection<string>)new List<string>()
                : (IReadOnlyCollection<string>)values.ToList());

        builder.Property(e => e.DisabledTypeNames)
            .HasField("_disabledTypeNames")
            .UsePropertyAccessMode(PropertyAccessMode.Field)
            .HasConversion(
                names => names.ToArray(),
                names => (IReadOnlyCollection<string>)names.ToList())
            .HasColumnType("text[]")
            .Metadata.SetValueComparer(disabledTypeNamesComparer);
    }
}
