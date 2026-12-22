using Domain.User.ValueObjects;

namespace Infrastructure.User.Configurations;

internal sealed class UserConfiguration : IEntityTypeConfiguration<Domain.User.Aggregates.User>
{
    public void Configure(EntityTypeBuilder<Domain.User.Aggregates.User> builder)
    {
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id);

        builder.OwnsOne(e => e.FullName, fn =>
        {
            fn.Property(f => f.FirstName)
                .HasColumnName("FirstName")
                .IsRequired()
                .HasMaxLength(100)
                .HasDefaultValue(string.Empty);

            fn.Property(f => f.LastName)
                .HasColumnName("LastName")
                .IsRequired()
                .HasMaxLength(100)
                .HasDefaultValue(string.Empty);
        })
        .Navigation(e => e.FullName)
        .IsRequired();

        builder.OwnsOne(e => e.Email, em =>
        {
            em.Property(e => e.Value)
                .HasColumnName("Email")
                .IsRequired()
                .HasMaxLength(256);

            em.HasIndex(e => e.Value).IsUnique();
        });

        builder.OwnsOne(e => e.PhoneNumber, pn =>
        {
            pn.Property(p => p.Value)
                .HasColumnName("PhoneNumber")
                .HasMaxLength(20);

            pn.HasIndex(s => s.Value)
                .IsUnique()
                .HasFilter("\"PhoneNumber\" IS NOT NULL");
        });

        builder.Property(e => e.ReferralCode).HasMaxLength(16);
        builder.HasIndex(e => e.ReferralCode)
            .IsUnique()
            .HasFilter("\"ReferralCode\" IS NOT NULL");

        builder.Property(e => e.PasswordHash).IsRequired(false).HasMaxLength(500);
        builder.Property(e => e.IsActive).IsRequired();
        builder.Property(e => e.IsAdmin).IsRequired();
        builder.Property(e => e.IsEmailVerified).IsRequired();
        builder.Property(e => e.FailedLoginAttempts).IsRequired();
        builder.Property(e => e.LockoutEnd);
        builder.Property(e => e.LastLoginAt);
        builder.Property(e => e.CreatedAt).IsRequired();
        builder.Property(e => e.UpdatedAt);

        builder.Property(e => e.DefaultAddressId)
            .HasConversion(
                id => id != null ? id.Value : (Guid?)null,
                value => value.HasValue ? UserAddressId.From(value.Value) : null);

        builder.HasQueryFilter(e => e.IsActive);
    }
}
