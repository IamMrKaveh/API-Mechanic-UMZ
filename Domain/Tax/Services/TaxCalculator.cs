namespace Domain.Tax.Services;

public static class TaxCalculator
{
    public static decimal Round(decimal value)
        => decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    public static decimal ExtractTax(decimal taxInclusiveAmount, decimal percentage)
    {
        if (percentage <= 0 || taxInclusiveAmount <= 0)
            return 0m;

        var divisor = 100m + percentage;
        return Round(taxInclusiveAmount * percentage / divisor);
    }

    public static decimal NetOf(decimal taxInclusiveAmount, decimal taxAmount)
        => Round(taxInclusiveAmount - taxAmount);
}
