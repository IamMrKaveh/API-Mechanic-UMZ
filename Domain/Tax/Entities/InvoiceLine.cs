using Domain.Tax.Enums;
using Domain.Tax.ValueObjects;

namespace Domain.Tax.Entities;

public sealed class InvoiceLine : Entity<InvoiceLineId>
{
    private InvoiceLine()
    { }

    public InvoiceId InvoiceId { get; private set; } = default!;
    public Guid? OrderItemId { get; private set; }
    public string Description { get; private set; } = string.Empty;
    public string? Sku { get; private set; }
    public int Quantity { get; private set; }
    public decimal UnitPrice { get; private set; }
    public decimal GrossAmount { get; private set; }
    public decimal DiscountAmount { get; private set; }
    public decimal TaxableAmount { get; private set; }
    public decimal TaxPercentage { get; private set; }
    public decimal TaxAmount { get; private set; }
    public decimal NetAmount { get; private set; }
    public string? TaxCategoryName { get; private set; }

    public static InvoiceLine Create(
        InvoiceId invoiceId,
        Guid? orderItemId,
        string description,
        string? sku,
        int quantity,
        decimal unitPrice,
        decimal grossAmount,
        decimal discountAmount,
        decimal taxableAmount,
        decimal taxPercentage,
        decimal taxAmount,
        decimal netAmount,
        string? taxCategoryName)
    {
        if (string.IsNullOrWhiteSpace(description))
            throw new DomainException("شرح ردیف فاکتور الزامی است.");

        if (quantity <= 0)
            throw new DomainException("تعداد ردیف فاکتور باید بزرگ‌تر از صفر باشد.");

        return new InvoiceLine
        {
            Id = InvoiceLineId.NewId(),
            InvoiceId = invoiceId,
            OrderItemId = orderItemId,
            Description = description.Trim(),
            Sku = sku?.Trim(),
            Quantity = quantity,
            UnitPrice = unitPrice,
            GrossAmount = grossAmount,
            DiscountAmount = discountAmount,
            TaxableAmount = taxableAmount,
            TaxPercentage = taxPercentage,
            TaxAmount = taxAmount,
            NetAmount = netAmount,
            TaxCategoryName = taxCategoryName
        };
    }
}
