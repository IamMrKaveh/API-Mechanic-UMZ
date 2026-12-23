namespace Application.Tax.Features.Shared;

public sealed record TaxCategoryDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string? Description { get; init; }
    public bool IsDefault { get; init; }
    public bool IsActive { get; init; }
    public decimal? EffectivePercentage { get; init; }
}

public sealed record TaxRateDto
{
    public Guid Id { get; init; }
    public Guid TaxCategoryId { get; init; }
    public decimal Percentage { get; init; }
    public DateTime EffectiveFrom { get; init; }
    public DateTime? EffectiveTo { get; init; }
}

public sealed record SellerIdentityDto
{
    public Guid Id { get; init; }
    public string SellerKey { get; init; } = string.Empty;
    public string LegalName { get; init; } = string.Empty;
    public string TaxIdentifier { get; init; } = string.Empty;
    public string? EconomicCode { get; init; }
    public string Address { get; init; } = string.Empty;
    public string PostalCode { get; init; } = string.Empty;
    public string PhoneNumber { get; init; } = string.Empty;
    public string? Email { get; init; }
    public bool IsActive { get; init; }
}

public sealed record InvoiceLineDto
{
    public Guid Id { get; init; }
    public string Description { get; init; } = string.Empty;
    public string? Sku { get; init; }
    public int Quantity { get; init; }
    public decimal UnitPrice { get; init; }
    public decimal GrossAmount { get; init; }
    public decimal DiscountAmount { get; init; }
    public decimal TaxableAmount { get; init; }
    public decimal TaxPercentage { get; init; }
    public decimal TaxAmount { get; init; }
    public decimal NetAmount { get; init; }
    public string? TaxCategoryName { get; init; }
}

public sealed record InvoiceDto
{
    public Guid Id { get; init; }
    public string Type { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string SubmissionStatus { get; init; } = string.Empty;
    public string InvoiceNumber { get; init; } = string.Empty;
    public Guid OrderId { get; init; }
    public Guid? OriginalInvoiceId { get; init; }
    public string? CreditNoteReason { get; init; }
    public int FiscalYear { get; init; }
    public long SequenceNumber { get; init; }
    public string Currency { get; init; } = string.Empty;
    public decimal SubTotal { get; init; }
    public decimal DiscountAmount { get; init; }
    public decimal ShippingCost { get; init; }
    public decimal ShippingTaxAmount { get; init; }
    public decimal TaxAmount { get; init; }
    public decimal TotalAmount { get; init; }
    public DateTime IssuedAt { get; init; }
    public string? AuthorityReference { get; init; }
    public string SellerLegalName { get; init; } = string.Empty;
    public string SellerTaxIdentifier { get; init; } = string.Empty;
    public string? SellerEconomicCode { get; init; }
    public string SellerAddress { get; init; } = string.Empty;
    public string SellerPostalCode { get; init; } = string.Empty;
    public string SellerPhoneNumber { get; init; } = string.Empty;
    public string BuyerFullName { get; init; } = string.Empty;
    public string BuyerPhoneNumber { get; init; } = string.Empty;
    public string BuyerAddress { get; init; } = string.Empty;
    public string BuyerPostalCode { get; init; } = string.Empty;
    public IReadOnlyList<InvoiceLineDto> Lines { get; init; } = [];
}

public sealed record InvoiceListItemDto
{
    public Guid Id { get; init; }
    public string InvoiceNumber { get; init; } = string.Empty;
    public string Type { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public Guid OrderId { get; init; }
    public decimal TotalAmount { get; init; }
    public decimal TaxAmount { get; init; }
    public DateTime IssuedAt { get; init; }
}
