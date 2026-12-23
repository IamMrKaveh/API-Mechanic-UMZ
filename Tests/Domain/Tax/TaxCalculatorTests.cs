using Domain.Tax.Services;

namespace Tests.Domain.Tax;

public class TaxCalculatorTests
{
    public static TheoryData<string, string, string> ExtractionCases() => new()
    {
        { "0", "10", "0" },
        { "-100", "10", "0" },
        { "100", "0", "0" },
        { "110000", "10", "10000" },
        { "99999", "9", "8256.80" }
    };

    [Theory]
    [MemberData(nameof(ExtractionCases))]
    public void ExtractTax_KeepsTheTaxInclusiveAmountIntact(string amount, string percentage, string expected)
    {
        var taxableAmount = decimal.Parse(amount, CultureInfo.InvariantCulture);
        var rate = decimal.Parse(percentage, CultureInfo.InvariantCulture);
        var expectedTax = decimal.Parse(expected, CultureInfo.InvariantCulture);

        var tax = TaxCalculator.ExtractTax(taxableAmount, rate);

        tax.ShouldBe(expectedTax);
        (TaxCalculator.NetOf(taxableAmount, tax) + tax).ShouldBe(TaxCalculator.Round(taxableAmount));
    }

    [Fact]
    public void Round_UsesAwayFromZeroOnTheSecondDecimal()
    {
        TaxCalculator.Round(1.005m).ShouldBe(1.01m);
        TaxCalculator.Round(1.004m).ShouldBe(1.00m);
        TaxCalculator.Round(-1.005m).ShouldBe(-1.01m);
    }

    [Fact]
    public void NetOf_AlwaysRebuildsTheTaxableAmount()
    {
        var taxable = 123_456.78m;
        var tax = TaxCalculator.ExtractTax(taxable, 9m);

        (TaxCalculator.NetOf(taxable, tax) + tax).ShouldBe(taxable);
    }
}
