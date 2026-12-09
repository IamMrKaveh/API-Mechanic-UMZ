using Domain.Shipping.ValueObjects;
using Domain.Variant.Entities;
using Domain.Variant.ValueObjects;

namespace Infrastructure.Variant.Configurations;

internal sealed class VariantShippingConfiguration : IEntityTypeConfiguration<VariantShipping>
{
    public void Configure(EntityTypeBuilder<VariantShipping> builder)
    {
        builder.HasKey(e => e.Id);

        builder.Property(e => e.Id);

        builder.Property(e => e.VariantId)
            .IsRequired();

        builder.Property(e => e.ShippingId)
            .IsRequired();

        builder.Property(e => e.Weight).HasColumnType("decimal(10,3)").IsRequired();
        builder.Property(e => e.Width).HasColumnType("decimal(10,3)").IsRequired();
        builder.Property(e => e.Height).HasColumnType("decimal(10,3)").IsRequired();
        builder.Property(e => e.Length).HasColumnType("decimal(10,3)").IsRequired();
        builder.Property(e => e.ShippingMultiplier).HasColumnType("decimal(10,3)").IsRequired().HasDefaultValue(1m);

        // Optional navigation: Shipping is globally filtered to non-deleted
        // rows, so a soft-deleted shipping method filters out of this
        // navigation while the VariantShipping row itself stays visible.
        builder.HasOne(e => e.Shipping)
            .WithMany()
            .HasForeignKey(e => e.ShippingId)
            .OnDelete(DeleteBehavior.Restrict)
            .IsRequired(false);

        builder.HasIndex(e => e.VariantId);
        builder.HasIndex(e => e.ShippingId);
    }
}
