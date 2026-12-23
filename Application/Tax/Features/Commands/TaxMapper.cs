using Application.Tax.Features.Shared;
using Domain.Tax.Aggregates;
using Domain.Tax.Entities;

namespace Application.Tax.Features.Commands;

public static class TaxMapper
{
    public static TaxCategoryDto ToDto(TaxCategory category, decimal? effectivePercentage) => new()
    {
        Id = category.Id.Value,
        Name = category.Name,
        Description = category.Description,
        IsDefault = category.IsDefault,
        IsActive = category.IsActive,
        EffectivePercentage = effectivePercentage
    };

    public static TaxRateDto ToDto(TaxRate rate) => new()
    {
        Id = rate.Id.Value,
        TaxCategoryId = rate.TaxCategoryId.Value,
        Percentage = rate.Percentage,
        EffectiveFrom = rate.EffectiveFrom,
        EffectiveTo = rate.EffectiveTo
    };

    public static SellerIdentityDto ToDto(SellerIdentity identity) => new()
    {
        Id = identity.Id.Value,
        SellerKey = identity.SellerKey,
        LegalName = identity.LegalName,
        TaxIdentifier = identity.TaxIdentifier,
        EconomicCode = identity.EconomicCode,
        Address = identity.Address,
        PostalCode = identity.PostalCode,
        PhoneNumber = identity.PhoneNumber,
        Email = identity.Email,
        IsActive = identity.IsActive
    };

    public static InvoiceDto ToDto(Invoice invoice) => new()
    {
        Id = invoice.Id.Value,
        Type = invoice.Type.ToString(),
        Status = invoice.Status.ToString(),
        SubmissionStatus = invoice.SubmissionStatus.ToString(),
        InvoiceNumber = invoice.InvoiceNumber,
        OrderId = invoice.OrderId,
        OriginalInvoiceId = invoice.OriginalInvoiceId?.Value,
        CreditNoteReason = invoice.CreditNoteReason,
        FiscalYear = invoice.FiscalYear,
        SequenceNumber = invoice.SequenceNumber,
        Currency = invoice.Currency,
        SubTotal = invoice.SubTotal,
        DiscountAmount = invoice.DiscountAmount,
        ShippingCost = invoice.ShippingCost,
        ShippingTaxAmount = invoice.ShippingTaxAmount,
        TaxAmount = invoice.TaxAmount,
        TotalAmount = invoice.TotalAmount,
        IssuedAt = invoice.IssuedAt,
        AuthorityReference = invoice.AuthorityReference,
        SellerLegalName = invoice.SellerLegalName,
        SellerTaxIdentifier = invoice.SellerTaxIdentifier,
        SellerEconomicCode = invoice.SellerEconomicCode,
        SellerAddress = invoice.SellerAddress,
        SellerPostalCode = invoice.SellerPostalCode,
        SellerPhoneNumber = invoice.SellerPhoneNumber,
        BuyerFullName = invoice.BuyerFullName,
        BuyerPhoneNumber = invoice.BuyerPhoneNumber,
        BuyerAddress = invoice.BuyerAddress,
        BuyerPostalCode = invoice.BuyerPostalCode,
        Lines = invoice.Lines.Select(ToDto).ToList()
    };

    public static InvoiceLineDto ToDto(InvoiceLine line) => new()
    {
        Id = line.Id.Value,
        Description = line.Description,
        Sku = line.Sku,
        Quantity = line.Quantity,
        UnitPrice = line.UnitPrice,
        GrossAmount = line.GrossAmount,
        DiscountAmount = line.DiscountAmount,
        TaxableAmount = line.TaxableAmount,
        TaxPercentage = line.TaxPercentage,
        TaxAmount = line.TaxAmount,
        NetAmount = line.NetAmount,
        TaxCategoryName = line.TaxCategoryName
    };

    public static InvoiceListItemDto ToListItem(Invoice invoice) => new()
    {
        Id = invoice.Id.Value,
        InvoiceNumber = invoice.InvoiceNumber,
        Type = invoice.Type.ToString(),
        Status = invoice.Status.ToString(),
        OrderId = invoice.OrderId,
        TotalAmount = invoice.TotalAmount,
        TaxAmount = invoice.TaxAmount,
        IssuedAt = invoice.IssuedAt
    };
}
