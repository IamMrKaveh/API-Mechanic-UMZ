namespace Application.Tax.Options;

public sealed class TaxOptions
{
    public const string SectionName = "Tax";

    public bool ShippingIsTaxable { get; set; }

    public int FiscalYearStartMonth { get; set; } = 3;

    public int FiscalYearStartDay { get; set; } = 21;

    public string DefaultSellerKey { get; set; } = "platform";
}
