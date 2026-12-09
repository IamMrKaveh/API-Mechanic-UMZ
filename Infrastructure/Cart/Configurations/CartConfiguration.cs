using Domain.Cart.ValueObjects;
using Domain.Discount.ValueObjects;
using Domain.User.ValueObjects;
using Infrastructure.Common.Extensions;

namespace Infrastructure.Cart.Configurations;

public sealed class CartConfiguration : IEntityTypeConfiguration<Domain.Cart.Aggregates.Cart>
{
    public void Configure(EntityTypeBuilder<Domain.Cart.Aggregates.Cart> builder)
    {
        builder.ToTable("Carts");

        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id);

        builder.AddInterceptorRowVersion();

        builder.Property(e => e.UserId)
            .HasConversion(
                v => v == null ? (Guid?)null : v.Value,
                v => v.HasValue ? UserId.From(v.Value) : null);

        builder.Property(e => e.GuestToken)
            .HasConversion(
                v => v == null ? null : v.Value,
                v => v == null ? null : GuestToken.Create(v))
            .HasMaxLength(256);

        builder.Property(e => e.AppliedDiscountCodeId)
            .HasConversion(
                v => v == null ? (Guid?)null : v.Value,
                v => v == null ? null : DiscountCodeId.From(v.Value));

        builder.Property(e => e.IsCheckedOut).IsRequired();
        builder.Property(e => e.CreatedAt).IsRequired();
        builder.Property(e => e.UpdatedAt);

        builder.HasIndex(e => new { e.UserId, e.IsCheckedOut });
        builder.HasIndex(e => new { e.GuestToken, e.IsCheckedOut });

        // Bind the User navigation to the UserId FK explicitly. The previous
        // HasOne<User>() (no navigation expression) only configured an
        // anonymous relationship, so EF additionally discovered the User
        // navigation by convention and created a shadow FK column "UserId1".
        builder.HasOne(e => e.User)
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .IsRequired(false)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasMany(e => e.CartItems)
            .WithOne(ci => ci.Cart)
            .HasForeignKey(ci => ci.CartId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
