using Domain.Purchase.Aggregates;
using Domain.Purchase.Entities;

namespace Infrastructure.Purchase.Configurations;

public sealed class SupplierConfiguration : IEntityTypeConfiguration<Supplier>
{
    public void Configure(EntityTypeBuilder<Supplier> builder)
    {
        builder.ToTable("Suppliers");
        builder.HasKey(s => s.Id);
        builder.Property(s => s.Id).ValueGeneratedNever();

        builder.Property(s => s.Name).HasMaxLength(200).IsRequired();
        builder.Property(s => s.ContactName).HasMaxLength(200);
        builder.Property(s => s.PhoneNumber).HasMaxLength(30);
        builder.Property(s => s.Email).HasMaxLength(200);
        builder.Property(s => s.LeadTimeDays);
        builder.Property(s => s.IsActive).IsRequired();
        builder.Property(s => s.CreatedAt).IsRequired();
        builder.Property(s => s.UpdatedAt).IsRequired();

        builder.HasIndex(s => s.Name).IsUnique();
    }
}

public sealed class SupplierVariantConfiguration : IEntityTypeConfiguration<SupplierVariant>
{
    public void Configure(EntityTypeBuilder<SupplierVariant> builder)
    {
        builder.ToTable("SupplierVariants");
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).ValueGeneratedNever();

        builder.Property(l => l.SupplierId).IsRequired();
        builder.Property(l => l.VariantId).IsRequired();
        builder.Property(l => l.IsPrimary).IsRequired();
        builder.Property(l => l.CreatedAt).IsRequired();

        builder.HasIndex(l => new { l.SupplierId, l.VariantId }).IsUnique();
        builder.HasIndex(l => l.VariantId);
    }
}

public sealed class PurchaseOrderConfiguration : IEntityTypeConfiguration<PurchaseOrder>
{
    public void Configure(EntityTypeBuilder<PurchaseOrder> builder)
    {
        builder.ToTable("PurchaseOrders");
        builder.HasKey(o => o.Id);
        builder.Property(o => o.Id).ValueGeneratedNever();

        builder.Property(o => o.SupplierId).IsRequired();
        builder.Property(o => o.WarehouseId);
        builder.Property(o => o.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(o => o.Note).HasMaxLength(500);
        builder.Property(o => o.CreatedAt).IsRequired();
        builder.Property(o => o.ReceivedAt);
        builder.Property(o => o.CancelledAt);

        builder.HasMany(o => o.Lines)
            .WithOne()
            .HasForeignKey(l => l.PurchaseOrderId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(o => o.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.HasIndex(o => o.SupplierId);
        builder.HasIndex(o => o.Status);
    }
}
