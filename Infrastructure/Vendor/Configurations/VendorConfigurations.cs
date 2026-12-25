using Domain.Vendor.Entities;
using Infrastructure.Common.Extensions;
using VendorAggregate = Domain.Vendor.Aggregates.Vendor;

namespace Infrastructure.Vendor.Configurations;

public sealed class VendorConfiguration : IEntityTypeConfiguration<VendorAggregate>
{
    public void Configure(EntityTypeBuilder<VendorAggregate> builder)
    {
        builder.ToTable("Vendors");
        builder.HasKey(v => v.Id);
        builder.Property(v => v.Id).ValueGeneratedNever();
        builder.AddInterceptorRowVersion();

        builder.Property(v => v.Name).HasMaxLength(VendorAggregate.NameMaxLength).IsRequired();
        builder.Property(v => v.LegalName).HasMaxLength(VendorAggregate.LegalNameMaxLength).IsRequired();
        builder.Property(v => v.TaxIdentifier).HasMaxLength(VendorAggregate.TaxIdentifierMaxLength).IsRequired();
        builder.Property(v => v.EconomicCode).HasMaxLength(VendorAggregate.EconomicCodeMaxLength);
        builder.Property(v => v.Address).HasMaxLength(VendorAggregate.AddressMaxLength).IsRequired();
        builder.Property(v => v.PostalCode).HasMaxLength(VendorAggregate.PostalCodeMaxLength).IsRequired();
        builder.Property(v => v.PhoneNumber).HasMaxLength(VendorAggregate.PhoneNumberMaxLength).IsRequired();
        builder.Property(v => v.Email).HasMaxLength(VendorAggregate.EmailMaxLength);
        builder.Property(v => v.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(v => v.ReviewNote).HasMaxLength(VendorAggregate.ReviewNoteMaxLength);
        builder.Property(v => v.ReviewedBy);
        builder.Property(v => v.ReviewedAt);
        builder.Property(v => v.CreatedAt).IsRequired();
        builder.Property(v => v.UpdatedAt);
        builder.Property(v => v.IsDeleted).IsRequired();
        builder.Property(v => v.DeletedAt);
        builder.Property(v => v.DeletedBy);

        builder.HasMany(v => v.Members)
            .WithOne()
            .HasForeignKey(m => m.VendorId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(v => v.Members).UsePropertyAccessMode(PropertyAccessMode.Field);
        builder.Ignore(v => v.DomainEvents);
        builder.HasQueryFilter(v => !v.IsDeleted);

        builder.HasIndex(v => v.TaxIdentifier)
            .IsUnique()
            .HasFilter("\"IsDeleted\" = false")
            .HasDatabaseName("IX_Vendors_TaxIdentifier");
        builder.HasIndex(v => v.Status);
        builder.HasIndex(v => v.Name);
    }
}

public sealed class VendorMemberConfiguration : IEntityTypeConfiguration<VendorMember>
{
    public void Configure(EntityTypeBuilder<VendorMember> builder)
    {
        builder.ToTable("VendorMembers");
        builder.HasKey(m => m.Id);
        builder.Property(m => m.Id).ValueGeneratedNever();

        builder.Property(m => m.VendorId).IsRequired();
        builder.Property(m => m.UserId).IsRequired();
        builder.Property(m => m.Role).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(m => m.AddedAt).IsRequired();

        builder.HasIndex(m => new { m.VendorId, m.UserId })
            .IsUnique()
            .HasDatabaseName("IX_VendorMembers_VendorId_UserId");
        builder.HasIndex(m => m.UserId);
    }
}
