using Domain.User.ValueObjects;
using Domain.Wallet.ValueObjects;

namespace Infrastructure.Wallet.Configurations;

public sealed class WalletConfiguration : IEntityTypeConfiguration<Domain.Wallet.Aggregates.Wallet>
{
    public void Configure(EntityTypeBuilder<Domain.Wallet.Aggregates.Wallet> builder)
    {
        builder.ToTable("Wallets");
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id);

        builder.Property(e => e.OwnerId)
            .HasColumnName("UserId")
            .IsRequired();

        builder.OwnsOne(e => e.Balance, b =>
        {
            b.Property(m => m.Amount)
                .HasColumnName("CurrentBalance")
                .HasColumnType("decimal(18,2)")
                .HasDefaultValue(0m)
                .IsRequired();
            b.Property(m => m.Currency)
                .HasColumnName("BalanceCurrency")
                .HasMaxLength(10)
                .HasDefaultValue("IRT")
                .IsRequired();
        });

        builder.Property(e => e.IsActive)
            .HasDefaultValue(true)
            .IsRequired();

        builder.Property(e => e.CreatedAt).IsRequired();
        builder.Property(e => e.UpdatedAt).IsRequired();

        builder.Property(e => e.FreezeReason).HasMaxLength(500);
        builder.Property(e => e.FrozenAt);
        builder.Property(e => e.FrozenBy)
            .HasConversion(
                id => id != null ? id.Value : (Guid?)null,
                value => value.HasValue ? UserId.From(value.Value) : null)
            .HasColumnName("FrozenBy");

        builder.Property<uint>("xmin")
            .HasColumnName("xmin")
            .HasColumnType("xid")
            .ValueGeneratedOnAddOrUpdate()
            .IsConcurrencyToken();

        // Optional navigation (see ReviewConfiguration): User is globally
        // filtered to active users, but wallets of inactive owners must stay
        // accessible for settlements/display, so the wallet row is not
        // filtered - only the Owner navigation can be null. The OwnerId
        // column stays NOT NULL via the property type.
        builder.HasOne(e => e.Owner)
            .WithMany()
            .HasForeignKey(e => e.OwnerId)
            .OnDelete(DeleteBehavior.Cascade)
            .IsRequired(false);

        builder.HasIndex(e => e.OwnerId).IsUnique().HasDatabaseName("IX_Wallets_UserId");
        builder.HasIndex(e => e.IsActive).HasDatabaseName("IX_Wallets_IsActive");

        builder.HasMany(w => w.DebitRequests)
            .WithOne()
            .HasForeignKey("WalletId")
            .OnDelete(DeleteBehavior.Cascade);

        builder.Ignore(w => w.ActiveReservations);

        builder.Metadata.FindNavigation(nameof(Domain.Wallet.Aggregates.Wallet.DebitRequests))!
            .SetPropertyAccessMode(PropertyAccessMode.Field);

        builder.Metadata.FindNavigation(nameof(Domain.Wallet.Aggregates.Wallet.Reservations))!
            .SetPropertyAccessMode(PropertyAccessMode.Field);

    }
}
