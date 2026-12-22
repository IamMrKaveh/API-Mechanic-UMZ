using Domain.Cart.Aggregates;
using Domain.Cart.Enum;
using Domain.Cart.ValueObjects;
using Domain.Discount.ValueObjects;
using Domain.User.ValueObjects;

namespace Infrastructure.Cart.Configurations;

public sealed class CartRecoveryJourneyConfiguration : IEntityTypeConfiguration<CartRecoveryJourney>
{
    public void Configure(EntityTypeBuilder<CartRecoveryJourney> builder)
    {
        builder.ToTable("CartRecoveryJourneys");

        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.Status)
            .HasConversion<string>()
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(e => e.DiscountCodeId)
            .HasConversion(
                id => id == null ? (Guid?)null : id.Value,
                value => value.HasValue ? DiscountCodeId.From(value.Value) : null);

        builder.Property(e => e.CreatedAt).IsRequired();
        builder.Property(e => e.UpdatedAt).IsRequired();

        builder.HasOne<Domain.Cart.Aggregates.Cart>()
            .WithMany()
            .HasForeignKey(e => e.CartId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<Domain.User.Aggregates.User>()
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne<Domain.Discount.Aggregates.DiscountCode>()
            .WithMany()
            .HasForeignKey(e => e.DiscountCodeId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(e => new { e.CartId, e.Status });
        builder.HasIndex(e => new { e.UserId, e.CreatedAt });
        builder.HasIndex(e => e.Status);
        builder.HasIndex(e => e.CartId)
            .IsUnique()
            .HasFilter("\"Status\" = 'Active'")
            .HasDatabaseName("IX_CartRecoveryJourneys_CartId_Active");
    }
}
