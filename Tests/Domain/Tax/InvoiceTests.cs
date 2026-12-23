using Domain.Tax.Aggregates;
using Domain.Tax.Enums;
using Domain.Tax.Services;
using Domain.Tax.ValueObjects;
using SharedKernel.Exceptions;

namespace Tests.Domain.Tax;

public class InvoiceTests
{
    private static readonly DateTime Now = new(2026, 12, 23, 9, 0, 0, DateTimeKind.Utc);

    private static InvoiceSellerSnapshot Seller() => new(
        "شرکت تست",
        "10103948211",
        "411598741263",
        "تهران، خیابان تست",
        "1234567890",
        "02188776655");

    private static InvoiceBuyerSnapshot Buyer(Guid? userId = null) => new(
        userId ?? Guid.NewGuid(),
        "خریدار تست",
        "09123456789",
        "تهران، خیابان خریدار",
        "0987654321");

    private static InvoiceLineInput Line(
        string description = "کالای تست",
        int quantity = 2,
        decimal unitPrice = 550_000m,
        decimal discount = 0m,
        decimal percentage = 10m)
    {
        var gross = TaxCalculator.Round(unitPrice * quantity);
        var taxable = TaxCalculator.Round(gross - discount);
        var tax = TaxCalculator.ExtractTax(taxable, percentage);

        return new InvoiceLineInput(
            Guid.NewGuid(),
            description,
            "SKU-1",
            quantity,
            unitPrice,
            gross,
            discount,
            taxable,
            percentage,
            tax,
            TaxCalculator.NetOf(taxable, tax),
            "عمومی");
    }

    [Fact]
    public void Issue_LineTaxesSumToTheInvoiceTax()
    {
        var lines = new[] { Line(), Line("کالای دوم", 1, 320_000m, 20_000m, 9m), Line("کالای سوم", 3, 75_500m) };

        var invoice = Invoice.Issue(
            InvoiceId.NewId(),
            "platform",
            2026,
            1,
            Guid.NewGuid(),
            Seller(),
            Buyer(),
            lines,
            shippingCost: 40_000m,
            shippingTaxAmount: 0m,
            "IRT",
            Now);

        invoice.TaxAmount.ShouldBe(invoice.Lines.Sum(l => l.TaxAmount) + invoice.ShippingTaxAmount);
        invoice.SubTotal.ShouldBe(invoice.Lines.Sum(l => l.GrossAmount));
        invoice.DiscountAmount.ShouldBe(invoice.Lines.Sum(l => l.DiscountAmount));
        invoice.TotalAmount.ShouldBe(invoice.SubTotal - invoice.DiscountAmount + invoice.ShippingCost);
    }

    [Fact]
    public void Issue_FormatsAGaplessNumberPerSellerAndFiscalYear()
    {
        var invoice = Invoice.Issue(
            InvoiceId.NewId(),
            "platform",
            2026,
            42,
            Guid.NewGuid(),
            Seller(),
            Buyer(),
            [Line()],
            0m,
            0m,
            "IRT",
            Now);

        invoice.InvoiceNumber.ShouldBe("INV-2026-000042");
        invoice.Type.ShouldBe(InvoiceType.Invoice);
        invoice.Status.ShouldBe(InvoiceStatus.Issued);
        invoice.SubmissionStatus.ShouldBe(TaxAuthoritySubmissionStatus.NotSubmitted);
    }

    [Fact]
    public void Issue_RejectsANonPositiveSequenceNumber()
    {
        Should.Throw<DomainException>(() => Invoice.Issue(
            InvoiceId.NewId(),
            "platform",
            2026,
            0,
            Guid.NewGuid(),
            Seller(),
            Buyer(),
            [Line()],
            0m,
            0m,
            "IRT",
            Now));
    }

    [Fact]
    public void Issue_RejectsAnInvoiceWithoutLines()
    {
        Should.Throw<DomainException>(() => Invoice.Issue(
            InvoiceId.NewId(),
            "platform",
            2026,
            1,
            Guid.NewGuid(),
            Seller(),
            Buyer(),
            [],
            0m,
            0m,
            "IRT",
            Now));
    }

    [Fact]
    public void IssueCreditNote_CopiesTheSellerAndBuyerOfTheOriginal()
    {
        var buyerId = Guid.NewGuid();
        var original = Invoice.Issue(
            InvoiceId.NewId(),
            "platform",
            2026,
            7,
            Guid.NewGuid(),
            Seller(),
            Buyer(buyerId),
            [Line()],
            10_000m,
            0m,
            "IRT",
            Now);

        var creditNote = Invoice.IssueCreditNote(
            InvoiceId.NewId(),
            original,
            "بازگشت سفارش",
            8,
            [Line()],
            10_000m,
            0m,
            Now);

        creditNote.IsCreditNote.ShouldBeTrue();
        creditNote.InvoiceNumber.ShouldBe("CN-2026-000008");
        creditNote.OriginalInvoiceId.ShouldBe(original.Id);
        creditNote.BuyerUserId.ShouldBe(buyerId);
        creditNote.SellerTaxIdentifier.ShouldBe(original.SellerTaxIdentifier);
        creditNote.CreditNoteReason.ShouldBe("بازگشت سفارش");
    }

    [Fact]
    public void IssueCreditNote_RejectsACreditNoteOfACreditNote()
    {
        var original = Invoice.Issue(
            InvoiceId.NewId(),
            "platform",
            2026,
            1,
            Guid.NewGuid(),
            Seller(),
            Buyer(),
            [Line()],
            0m,
            0m,
            "IRT",
            Now);

        var creditNote = Invoice.IssueCreditNote(
            InvoiceId.NewId(),
            original,
            "بازگشت",
            2,
            [Line()],
            0m,
            0m,
            Now);

        Should.Throw<DomainException>(() => Invoice.IssueCreditNote(
            InvoiceId.NewId(),
            creditNote,
            "بازگشت دوباره",
            3,
            [Line()],
            0m,
            0m,
            Now));
    }

    [Fact]
    public void Submission_RecordsEveryAttemptAndNeverLosesTheError()
    {
        var invoice = Invoice.Issue(
            InvoiceId.NewId(),
            "platform",
            2026,
            1,
            Guid.NewGuid(),
            Seller(),
            Buyer(),
            [Line()],
            0m,
            0m,
            "IRT",
            Now);

        invoice.MarkSubmissionFailed("timeout");
        invoice.SubmissionAttempts.ShouldBe(1);
        invoice.Status.ShouldBe(InvoiceStatus.SubmissionFailed);
        invoice.SubmissionError.ShouldBe("timeout");

        invoice.MarkSubmitted("REF-1", Now);
        invoice.SubmissionAttempts.ShouldBe(2);
        invoice.Status.ShouldBe(InvoiceStatus.Submitted);
        invoice.SubmissionError.ShouldBeNull();

        invoice.MarkAccepted(Now);
        invoice.Status.ShouldBe(InvoiceStatus.Accepted);
        invoice.SubmissionStatus.ShouldBe(TaxAuthoritySubmissionStatus.Accepted);
    }
}
