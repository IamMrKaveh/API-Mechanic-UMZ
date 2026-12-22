using GiftCardEntity = global::Domain.GiftCard.Aggregates.GiftCard;
using Domain.GiftCard.Enums;

namespace Infrastructure.GiftCard.Configurations;

public sealed class GiftCardConfiguration : IEntityTypeConfiguration<GiftCardEntity>
{
    public void Configure(EntityTypeBuilder<GiftCardEntity> builder)
    {
        builder.ToTable("GiftCards");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.CodeHash).HasMaxLength(128).IsRequired();
        builder.Property(e => e.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(e => e.Amount).HasPrecision(18, 2).IsRequired();
        builder.Property(e => e.IssuedAt).IsRequired();
        builder.Property(e => e.ExpiresAt).IsRequired();

        builder.Property<uint>("xmin")
            .HasColumnName("xmin")
            .HasColumnType("xid")
            .ValueGeneratedOnAddOrUpdate()
            .IsConcurrencyToken();

        builder.HasOne<Domain.Order.Aggregates.Order>()
            .WithMany()
            .HasForeignKey(e => e.OrderId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Domain.Product.Aggregates.Product>()
            .WithMany()
            .HasForeignKey(e => e.ProductId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Domain.User.Aggregates.User>()
            .WithMany()
            .HasForeignKey(e => e.RedeemedByUserId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasIndex(e => e.CodeHash).IsUnique();
        builder.HasIndex(e => new { e.OrderId, e.ProductId });
        builder.HasIndex(e => new { e.Status, e.ExpiresAt });
    }
}
