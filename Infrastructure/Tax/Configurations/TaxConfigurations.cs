using Domain.Tax.Aggregates;
using Domain.Tax.Entities;

namespace Infrastructure.Tax.Configurations;

public sealed class TaxCategoryConfiguration : IEntityTypeConfiguration<TaxCategory>
{
    public void Configure(EntityTypeBuilder<TaxCategory> builder)
    {
        builder.ToTable("TaxCategories");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.Name).HasMaxLength(120).IsRequired();
        builder.Property(e => e.Description).HasMaxLength(500);
        builder.Property(e => e.IsDefault).IsRequired();
        builder.Property(e => e.IsActive).IsRequired();
        builder.Property(e => e.CreatedAt).IsRequired();
        builder.Property(e => e.UpdatedAt).IsRequired();

        builder.HasIndex(e => e.Name).IsUnique();
        builder.HasIndex(e => e.IsDefault);
    }
}

public sealed class TaxRateConfiguration : IEntityTypeConfiguration<TaxRate>
{
    public void Configure(EntityTypeBuilder<TaxRate> builder)
    {
        builder.ToTable("TaxRates");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.TaxCategoryId).IsRequired();
        builder.Property(e => e.Percentage).HasPrecision(18, 4).IsRequired();
        builder.Property(e => e.EffectiveFrom).IsRequired();
        builder.Property(e => e.EffectiveTo);
        builder.Property(e => e.CreatedAt).IsRequired();

        builder.HasIndex(e => new { e.TaxCategoryId, e.EffectiveFrom });

        builder.HasOne<TaxCategory>()
            .WithMany()
            .HasForeignKey(e => e.TaxCategoryId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}

public sealed class SellerIdentityConfiguration : IEntityTypeConfiguration<SellerIdentity>
{
    public void Configure(EntityTypeBuilder<SellerIdentity> builder)
    {
        builder.ToTable("SellerIdentities");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.SellerKey).HasMaxLength(64).IsRequired();
        builder.Property(e => e.LegalName).HasMaxLength(200).IsRequired();
        builder.Property(e => e.TaxIdentifier).HasMaxLength(64).IsRequired();
        builder.Property(e => e.EconomicCode).HasMaxLength(64);
        builder.Property(e => e.Address).HasMaxLength(500).IsRequired();
        builder.Property(e => e.PostalCode).HasMaxLength(20).IsRequired();
        builder.Property(e => e.PhoneNumber).HasMaxLength(30).IsRequired();
        builder.Property(e => e.Email).HasMaxLength(200);
        builder.Property(e => e.IsActive).IsRequired();
        builder.Property(e => e.CreatedAt).IsRequired();
        builder.Property(e => e.UpdatedAt).IsRequired();

        builder.HasIndex(e => e.SellerKey).IsUnique();
    }
}

public sealed class InvoiceConfiguration : IEntityTypeConfiguration<Invoice>
{
    public void Configure(EntityTypeBuilder<Invoice> builder)
    {
        builder.ToTable("Invoices");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.Type).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(e => e.Status).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(e => e.SubmissionStatus).HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(e => e.SellerKey).HasMaxLength(64).IsRequired();
        builder.Property(e => e.FiscalYear).IsRequired();
        builder.Property(e => e.SequenceNumber).IsRequired();
        builder.Property(e => e.InvoiceNumber).HasMaxLength(50).IsRequired();
        builder.Property(e => e.OrderId).IsRequired();
        builder.Property(e => e.CreditNoteReason).HasMaxLength(500);

        builder.Property(e => e.SellerLegalName).HasMaxLength(200).IsRequired();
        builder.Property(e => e.SellerTaxIdentifier).HasMaxLength(64).IsRequired();
        builder.Property(e => e.SellerEconomicCode).HasMaxLength(64);
        builder.Property(e => e.SellerAddress).HasMaxLength(500).IsRequired();
        builder.Property(e => e.SellerPostalCode).HasMaxLength(20).IsRequired();
        builder.Property(e => e.SellerPhoneNumber).HasMaxLength(30).IsRequired();

        builder.Property(e => e.BuyerUserId).IsRequired();
        builder.Property(e => e.BuyerFullName).HasMaxLength(200).IsRequired();
        builder.Property(e => e.BuyerPhoneNumber).HasMaxLength(30).IsRequired();
        builder.Property(e => e.BuyerAddress).HasMaxLength(500).IsRequired();
        builder.Property(e => e.BuyerPostalCode).HasMaxLength(20).IsRequired();

        builder.Property(e => e.Currency).HasMaxLength(5).IsRequired();
        builder.Property(e => e.SubTotal).HasPrecision(18, 2).IsRequired();
        builder.Property(e => e.DiscountAmount).HasPrecision(18, 2).IsRequired();
        builder.Property(e => e.ShippingCost).HasPrecision(18, 2).IsRequired();
        builder.Property(e => e.ShippingTaxAmount).HasPrecision(18, 2).IsRequired();
        builder.Property(e => e.TaxAmount).HasPrecision(18, 2).IsRequired();
        builder.Property(e => e.TotalAmount).HasPrecision(18, 2).IsRequired();

        builder.Property(e => e.IssuedAt).IsRequired();
        builder.Property(e => e.AuthorityReference).HasMaxLength(120);
        builder.Property(e => e.SubmittedAt);
        builder.Property(e => e.SubmissionError).HasMaxLength(1000);
        builder.Property(e => e.SubmissionAttempts).IsRequired();

        builder.Property(e => e.OriginalInvoiceId)
            .HasConversion(
                v => v == null ? (Guid?)null : v.Value,
                v => v == null ? null : Domain.Tax.ValueObjects.InvoiceId.From(v.Value));

        builder.HasIndex(e => new { e.SellerKey, e.FiscalYear, e.SequenceNumber }).IsUnique();
        builder.HasIndex(e => e.InvoiceNumber).IsUnique();
        builder.HasIndex(e => e.OrderId);
        builder.HasIndex(e => e.BuyerUserId);
        builder.HasIndex(e => e.OriginalInvoiceId);

        builder.HasMany(e => e.Lines)
            .WithOne()
            .HasForeignKey(l => l.InvoiceId)
            .OnDelete(DeleteBehavior.Cascade);

        builder.Navigation(e => e.Lines).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public sealed class InvoiceLineConfiguration : IEntityTypeConfiguration<InvoiceLine>
{
    public void Configure(EntityTypeBuilder<InvoiceLine> builder)
    {
        builder.ToTable("InvoiceLines");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.InvoiceId).IsRequired();
        builder.Property(e => e.OrderItemId);
        builder.Property(e => e.Description).HasMaxLength(500).IsRequired();
        builder.Property(e => e.Sku).HasMaxLength(100);
        builder.Property(e => e.Quantity).IsRequired();
        builder.Property(e => e.UnitPrice).HasPrecision(18, 2).IsRequired();
        builder.Property(e => e.GrossAmount).HasPrecision(18, 2).IsRequired();
        builder.Property(e => e.DiscountAmount).HasPrecision(18, 2).IsRequired();
        builder.Property(e => e.TaxableAmount).HasPrecision(18, 2).IsRequired();
        builder.Property(e => e.TaxPercentage).HasPrecision(18, 4).IsRequired();
        builder.Property(e => e.TaxAmount).HasPrecision(18, 2).IsRequired();
        builder.Property(e => e.NetAmount).HasPrecision(18, 2).IsRequired();
        builder.Property(e => e.TaxCategoryName).HasMaxLength(120);

        builder.HasIndex(e => e.InvoiceId);
    }
}

public sealed class InvoiceSequenceConfiguration : IEntityTypeConfiguration<InvoiceSequence>
{
    public void Configure(EntityTypeBuilder<InvoiceSequence> builder)
    {
        builder.ToTable("InvoiceSequences");
        builder.HasKey(e => e.Id);
        builder.Property(e => e.Id).ValueGeneratedNever();

        builder.Property(e => e.SellerKey).HasMaxLength(64).IsRequired();
        builder.Property(e => e.FiscalYear).IsRequired();
        builder.Property(e => e.LastNumber).IsRequired();

        builder.HasIndex(e => new { e.SellerKey, e.FiscalYear }).IsUnique();
    }
}
