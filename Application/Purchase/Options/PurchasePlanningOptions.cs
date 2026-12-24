namespace Application.Purchase.Options;

public sealed class PurchasePlanningOptions
{
    public const string SectionName = "PurchasePlanning";

    public int SalesWindowDays { get; set; } = 30;

    public int SafetyDays { get; set; } = 7;

    public int SuggestionLimit { get; set; } = 200;
}
