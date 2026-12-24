using Domain.Purchase.Services;

namespace Tests.Phase3.Purchase;

public class PurchasePlannerTests
{
    private static PurchaseSuggestionInput Input(
        int onHand = 10,
        int reserved = 0,
        int incoming = 0,
        int sold = 300,
        int? leadTimeDays = 10,
        Guid? supplierId = null,
        string? supplierName = "تأمین‌کننده",
        string sku = "SKU-1")
        => new(
            Guid.NewGuid(),
            sku,
            "کالای تست",
            supplierId ?? Guid.NewGuid(),
            supplierName,
            leadTimeDays,
            onHand,
            reserved,
            incoming,
            sold);

    [Fact]
    public void Suggest_ExplainsEveryInputOfTheDecision()
    {
        var suggestion = PurchasePlanner.Suggest(Input(onHand: 20, sold: 300, leadTimeDays: 10), 30, 7);

        suggestion.SalesWindowDays.ShouldBe(30);
        suggestion.SoldInWindow.ShouldBe(300);
        suggestion.AverageDailySales.ShouldBe(10m);
        suggestion.LeadTimeDays.ShouldBe(10);
        suggestion.SafetyDays.ShouldBe(7);
        suggestion.ReorderPoint.ShouldBe(170);
        suggestion.SuggestedQuantity.ShouldBe(150);
        suggestion.Explanation.ShouldContain("10");
        suggestion.Explanation.ShouldContain("170");
        suggestion.LeadTimeMissing.ShouldBeFalse();
    }

    [Fact]
    public void Suggest_ALeadTimeChangeMovesTheReorderPoint()
    {
        var shortLead = PurchasePlanner.Suggest(Input(sold: 300, leadTimeDays: 5), 30, 7);
        var longLead = PurchasePlanner.Suggest(Input(sold: 300, leadTimeDays: 20), 30, 7);

        shortLead.ReorderPoint.ShouldBe(120);
        longLead.ReorderPoint.ShouldBe(270);
        longLead.SuggestedQuantity.ShouldBeGreaterThan(shortLead.SuggestedQuantity);
    }

    [Fact]
    public void Suggest_NeverRecommendsANegativeQuantity()
    {
        var suggestion = PurchasePlanner.Suggest(Input(onHand: 500, incoming: 100, sold: 30, leadTimeDays: 5), 30, 7);

        suggestion.SuggestedQuantity.ShouldBe(0);
        suggestion.ReorderPoint.ShouldBe(12);
    }

    [Fact]
    public void Suggest_CountsIncomingAndReservedStock()
    {
        var suggestion = PurchasePlanner.Suggest(
            Input(onHand: 100, reserved: 30, incoming: 50, sold: 300, leadTimeDays: 10),
            30,
            7);

        suggestion.ReorderPoint.ShouldBe(170);
        suggestion.SuggestedQuantity.ShouldBe(50);
    }

    [Fact]
    public void Suggest_NoSalesMeansNoSuggestion()
    {
        var suggestion = PurchasePlanner.Suggest(Input(onHand: 0, sold: 0, leadTimeDays: 10), 30, 7);

        suggestion.ReorderPoint.ShouldBe(0);
        suggestion.SuggestedQuantity.ShouldBe(0);
    }

    [Fact]
    public void Suggest_ASupplierWithoutALeadTimeIsSurfaced()
    {
        var suggestion = PurchasePlanner.Suggest(Input(sold: 300, leadTimeDays: null), 30, 7);

        suggestion.LeadTimeMissing.ShouldBeTrue();
        suggestion.ReorderPoint.ShouldBeNull();
        suggestion.SuggestedQuantity.ShouldBe(0);
        suggestion.Explanation.ShouldContain("مدت تحویل");
    }

    [Fact]
    public void Suggest_AVariantWithoutASupplierIsSurfaced()
    {
        var input = new PurchaseSuggestionInput(
            Guid.NewGuid(),
            "SKU-2",
            "کالا",
            null,
            null,
            null,
            5,
            0,
            0,
            120);

        var suggestion = PurchasePlanner.Suggest(input, 30, 7);

        suggestion.SupplierId.ShouldBeNull();
        suggestion.SuggestedQuantity.ShouldBe(0);
        suggestion.LeadTimeMissing.ShouldBeFalse();
        suggestion.Explanation.ShouldContain("تأمین‌کننده");
    }

    [Fact]
    public void Suggest_TreatsANonPositiveWindowAsOneDay()
    {
        var suggestion = PurchasePlanner.Suggest(Input(sold: 10, onHand: 0, leadTimeDays: 1), 0, 0);

        suggestion.SalesWindowDays.ShouldBe(1);
        suggestion.AverageDailySales.ShouldBe(10m);
        suggestion.ReorderPoint.ShouldBe(10);
    }
}
