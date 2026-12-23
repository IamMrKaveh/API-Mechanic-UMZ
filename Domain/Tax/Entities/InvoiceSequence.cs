using Domain.Tax.ValueObjects;

namespace Domain.Tax.Entities;

public sealed class InvoiceSequence : Entity<InvoiceSequenceId>
{
    private InvoiceSequence()
    { }

    public string SellerKey { get; private set; } = string.Empty;
    public int FiscalYear { get; private set; }
    public long LastNumber { get; private set; }

    public static InvoiceSequence Create(string sellerKey, int fiscalYear)
    {
        if (string.IsNullOrWhiteSpace(sellerKey))
            throw new DomainException("کلید فروشنده برای شمارنده فاکتور الزامی است.");

        return new InvoiceSequence
        {
            Id = InvoiceSequenceId.NewId(),
            SellerKey = sellerKey.Trim(),
            FiscalYear = fiscalYear,
            LastNumber = 0
        };
    }

    public long Next()
    {
        LastNumber += 1;
        return LastNumber;
    }
}
