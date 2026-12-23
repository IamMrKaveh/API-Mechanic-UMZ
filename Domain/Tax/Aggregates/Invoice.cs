using Domain.Tax.Entities;
using Domain.Tax.Enums;
using Domain.Tax.Events;
using Domain.Tax.ValueObjects;

namespace Domain.Tax.Aggregates;

public sealed class Invoice : AggregateRoot<InvoiceId>
{
    private readonly List<InvoiceLine> _lines = [];

    private Invoice()
    { }

    public InvoiceType Type { get; private set; }
    public InvoiceStatus Status { get; private set; }
    public TaxAuthoritySubmissionStatus SubmissionStatus { get; private set; }
    public string SellerKey { get; private set; } = string.Empty;
    public int FiscalYear { get; private set; }
    public long SequenceNumber { get; private set; }
    public string InvoiceNumber { get; private set; } = string.Empty;

    public Guid OrderId { get; private set; }
    public InvoiceId? OriginalInvoiceId { get; private set; }
    public string? CreditNoteReason { get; private set; }

    public string SellerLegalName { get; private set; } = string.Empty;
    public string SellerTaxIdentifier { get; private set; } = string.Empty;
    public string? SellerEconomicCode { get; private set; }
    public string SellerAddress { get; private set; } = string.Empty;
    public string SellerPostalCode { get; private set; } = string.Empty;
    public string SellerPhoneNumber { get; private set; } = string.Empty;

    public Guid BuyerUserId { get; private set; }
    public string BuyerFullName { get; private set; } = string.Empty;
    public string BuyerPhoneNumber { get; private set; } = string.Empty;
    public string BuyerAddress { get; private set; } = string.Empty;
    public string BuyerPostalCode { get; private set; } = string.Empty;

    public string Currency { get; private set; } = "IRT";
    public decimal SubTotal { get; private set; }
    public decimal DiscountAmount { get; private set; }
    public decimal ShippingCost { get; private set; }
    public decimal ShippingTaxAmount { get; private set; }
    public decimal TaxAmount { get; private set; }
    public decimal TotalAmount { get; private set; }

    public DateTime IssuedAt { get; private set; }
    public string? AuthorityReference { get; private set; }
    public DateTime? SubmittedAt { get; private set; }
    public string? SubmissionError { get; private set; }
    public int SubmissionAttempts { get; private set; }

    public IReadOnlyList<InvoiceLine> Lines => _lines.AsReadOnly();

    public bool IsCreditNote => Type == InvoiceType.CreditNote;

    public static Invoice Issue(
        InvoiceId id,
        string sellerKey,
        int fiscalYear,
        long sequenceNumber,
        Guid orderId,
        InvoiceSellerSnapshot seller,
        InvoiceBuyerSnapshot buyer,
        IReadOnlyCollection<InvoiceLineInput> lines,
        decimal shippingCost,
        decimal shippingTaxAmount,
        string currency,
        DateTime issuedAt)
    {
        ArgumentNullException.ThrowIfNull(seller);
        ArgumentNullException.ThrowIfNull(buyer);

        if (string.IsNullOrWhiteSpace(sellerKey))
            throw new DomainException("کلید فروشنده الزامی است.");

        if (sequenceNumber <= 0)
            throw new DomainException("شماره ترتیبی فاکتور باید بزرگ‌تر از صفر باشد.");

        if (lines.Count == 0)
            throw new DomainException("فاکتور بدون ردیف معتبر نیست.");

        var invoice = new Invoice
        {
            Id = id,
            Type = InvoiceType.Invoice,
            Status = InvoiceStatus.Issued,
            SubmissionStatus = TaxAuthoritySubmissionStatus.NotSubmitted,
            SellerKey = sellerKey.Trim(),
            FiscalYear = fiscalYear,
            SequenceNumber = sequenceNumber,
            InvoiceNumber = FormatNumber(InvoiceType.Invoice, fiscalYear, sequenceNumber),
            OrderId = orderId,
            SellerLegalName = seller.LegalName,
            SellerTaxIdentifier = seller.TaxIdentifier,
            SellerEconomicCode = seller.EconomicCode,
            SellerAddress = seller.Address,
            SellerPostalCode = seller.PostalCode,
            SellerPhoneNumber = seller.PhoneNumber,
            BuyerUserId = buyer.UserId,
            BuyerFullName = buyer.FullName,
            BuyerPhoneNumber = buyer.PhoneNumber,
            BuyerAddress = buyer.Address,
            BuyerPostalCode = buyer.PostalCode,
            Currency = currency,
            ShippingCost = Round(shippingCost),
            ShippingTaxAmount = Round(shippingTaxAmount),
            IssuedAt = issuedAt
        };

        foreach (var input in lines)
            invoice._lines.Add(InvoiceLine.Create(
                id,
                input.OrderItemId,
                input.Description,
                input.Sku,
                input.Quantity,
                Round(input.UnitPrice),
                Round(input.GrossAmount),
                Round(input.DiscountAmount),
                Round(input.TaxableAmount),
                input.TaxPercentage,
                Round(input.TaxAmount),
                Round(input.NetAmount),
                input.TaxCategoryName));

        invoice.RecalculateTotals();

        invoice.RaiseDomainEvent(new InvoiceIssuedEvent(
            id, orderId, invoice.InvoiceNumber, invoice.TotalAmount, invoice.TaxAmount, issuedAt));

        return invoice;
    }

    public static Invoice IssueCreditNote(
        InvoiceId id,
        Invoice original,
        string reason,
        long sequenceNumber,
        IReadOnlyCollection<InvoiceLineInput> lines,
        decimal shippingCost,
        decimal shippingTaxAmount,
        DateTime issuedAt)
    {
        ArgumentNullException.ThrowIfNull(original);

        if (string.IsNullOrWhiteSpace(reason))
            throw new DomainException("علت صدور صورتحساب اصلاحی الزامی است.");

        if (original.IsCreditNote)
            throw new DomainException("صورتحساب اصلاحی برای یک صورتحساب اصلاحی مجاز نیست.");

        if (lines.Count == 0)
            throw new DomainException("صورتحساب اصلاحی بدون ردیف معتبر نیست.");

        var creditNote = new Invoice
        {
            Id = id,
            Type = InvoiceType.CreditNote,
            Status = InvoiceStatus.Issued,
            SubmissionStatus = TaxAuthoritySubmissionStatus.NotSubmitted,
            SellerKey = original.SellerKey,
            FiscalYear = original.FiscalYear,
            SequenceNumber = sequenceNumber,
            InvoiceNumber = FormatNumber(InvoiceType.CreditNote, original.FiscalYear, sequenceNumber),
            OrderId = original.OrderId,
            OriginalInvoiceId = original.Id,
            CreditNoteReason = reason.Trim(),
            SellerLegalName = original.SellerLegalName,
            SellerTaxIdentifier = original.SellerTaxIdentifier,
            SellerEconomicCode = original.SellerEconomicCode,
            SellerAddress = original.SellerAddress,
            SellerPostalCode = original.SellerPostalCode,
            SellerPhoneNumber = original.SellerPhoneNumber,
            BuyerUserId = original.BuyerUserId,
            BuyerFullName = original.BuyerFullName,
            BuyerPhoneNumber = original.BuyerPhoneNumber,
            BuyerAddress = original.BuyerAddress,
            BuyerPostalCode = original.BuyerPostalCode,
            Currency = original.Currency,
            ShippingCost = Round(shippingCost),
            ShippingTaxAmount = Round(shippingTaxAmount),
            IssuedAt = issuedAt
        };

        foreach (var input in lines)
            creditNote._lines.Add(InvoiceLine.Create(
                id,
                input.OrderItemId,
                input.Description,
                input.Sku,
                input.Quantity,
                Round(input.UnitPrice),
                Round(input.GrossAmount),
                Round(input.DiscountAmount),
                Round(input.TaxableAmount),
                input.TaxPercentage,
                Round(input.TaxAmount),
                Round(input.NetAmount),
                input.TaxCategoryName));

        creditNote.RecalculateTotals();

        creditNote.RaiseDomainEvent(new CreditNoteIssuedEvent(
            id, original.Id, original.OrderId, creditNote.InvoiceNumber, creditNote.TotalAmount, issuedAt));

        return creditNote;
    }

    public void MarkSubmitted(string authorityReference, DateTime now)
    {
        if (string.IsNullOrWhiteSpace(authorityReference))
            throw new DomainException("شناسه مرجع سازمان امور مالیاتی الزامی است.");

        SubmissionAttempts += 1;
        SubmissionStatus = TaxAuthoritySubmissionStatus.Pending;
        AuthorityReference = authorityReference.Trim();
        SubmittedAt = now;
        SubmissionError = null;
        Status = InvoiceStatus.Submitted;
    }

    public void MarkAccepted(DateTime now)
    {
        SubmissionAttempts += 1;
        SubmissionStatus = TaxAuthoritySubmissionStatus.Accepted;
        Status = InvoiceStatus.Accepted;
        SubmissionError = null;
        SubmittedAt ??= now;
    }

    public void MarkRejected(string error, DateTime now)
    {
        SubmissionAttempts += 1;
        SubmissionStatus = TaxAuthoritySubmissionStatus.Rejected;
        Status = InvoiceStatus.Rejected;
        SubmissionError = error;
        SubmittedAt ??= now;
    }

    public void MarkSubmissionFailed(string error)
    {
        SubmissionAttempts += 1;
        SubmissionStatus = TaxAuthoritySubmissionStatus.Failed;
        Status = InvoiceStatus.SubmissionFailed;
        SubmissionError = error;
    }

    private void RecalculateTotals()
    {
        SubTotal = Round(_lines.Sum(l => l.GrossAmount));
        DiscountAmount = Round(_lines.Sum(l => l.DiscountAmount));
        TaxAmount = Round(_lines.Sum(l => l.TaxAmount) + ShippingTaxAmount);
        TotalAmount = Round(SubTotal - DiscountAmount + ShippingCost);
    }

    private static string FormatNumber(InvoiceType type, int fiscalYear, long sequenceNumber)
    {
        var prefix = type == InvoiceType.CreditNote ? "CN" : "INV";
        return $"{prefix}-{fiscalYear}-{sequenceNumber:D6}";
    }

    private static decimal Round(decimal value) => decimal.Round(value, 2, MidpointRounding.AwayFromZero);
}

public sealed record InvoiceSellerSnapshot(
    string LegalName,
    string TaxIdentifier,
    string? EconomicCode,
    string Address,
    string PostalCode,
    string PhoneNumber);

public sealed record InvoiceBuyerSnapshot(
    Guid UserId,
    string FullName,
    string PhoneNumber,
    string Address,
    string PostalCode);

public sealed record InvoiceLineInput(
    Guid? OrderItemId,
    string Description,
    string? Sku,
    int Quantity,
    decimal UnitPrice,
    decimal GrossAmount,
    decimal DiscountAmount,
    decimal TaxableAmount,
    decimal TaxPercentage,
    decimal TaxAmount,
    decimal NetAmount,
    string? TaxCategoryName);
