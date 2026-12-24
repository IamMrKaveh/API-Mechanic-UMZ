using Domain.Pricing.Services;

namespace Tests.Phase3.Pricing;

public class PriceAdvisorTests
{
    private static readonly DateTime Now = new(2026, 12, 24, 9, 0, 0, DateTimeKind.Utc);

    private static PriceGuardrailOptions Options(
        decimal maxChange = 15m,
        decimal minMargin = 30m,
        int cooldown = 7,
        decimal targetCover = 30m,
        decimal step = 5m)
        => new(maxChange, minMargin, cooldown, targetCover, step);

    private static PriceSignalInput Input(
        decimal price = 1_000_000m,
        decimal avgDaily = 10m,
        int stock = 600,
        decimal? cost = null,
        DateTime? lastAccepted = null)
        => new(price, avgDaily, stock, cost, lastAccepted);

    [Fact]
    public void Suggest_OverstockedVariantGetsAMarkdownWithExplanation()
    {
        var advice = PriceAdvisor.Suggest(Input(stock: 600, avgDaily: 10), Options(), Now);

        advice.ShouldNotBeNull();
        advice!.StockCoverDays.ShouldBe(60m);
        advice.SuggestedPrice.ShouldBe(950_000m);
        advice.ChangePercent.ShouldBe(5m);
        advice.Explanation.ShouldContain("60");
        advice.Explanation.ShouldContain("30");
    }

    [Fact]
    public void Suggest_HealthyCoverIsAHold()
    {
        var advice = PriceAdvisor.Suggest(Input(stock: 200, avgDaily: 10), Options(), Now);

        advice.ShouldBeNull();
    }

    [Fact]
    public void Suggest_LargerOverstockStepsUpButNeverBeyondTheMaxChange()
    {
        var advice = PriceAdvisor.Suggest(Input(stock: 3000, avgDaily: 10), Options(maxChange: 15m), Now);

        advice.ShouldNotBeNull();
        advice!.ChangePercent.ShouldBeLessThanOrEqualTo(15m);
        advice.SuggestedPrice.ShouldBe(850_000m);
        advice.ClampedByGuardrail.ShouldBeTrue();
    }

    [Fact]
    public void Suggest_TheMarginFloorRaisesThePrice()
    {
        var advice = PriceAdvisor.Suggest(
            Input(price: 1_000_000m, stock: 3000, avgDaily: 10, cost: 600_000m),
            Options(minMargin: 30m, maxChange: 15m),
            Now);

        advice.ShouldNotBeNull();
        advice!.SuggestedPrice.ShouldBe(857_143m);
        advice.ClampedByGuardrail.ShouldBeTrue();
        advice.Explanation.ShouldContain("حاشیه سود");
    }

    [Fact]
    public void Suggest_CooldownSuppressesANewSuggestion()
    {
        var advice = PriceAdvisor.Suggest(
            Input(stock: 600, avgDaily: 10, lastAccepted: Now.AddDays(-2)),
            Options(cooldown: 7),
            Now);

        advice.ShouldBeNull();
    }

    [Fact]
    public void Suggest_ACooldownThatPassedAllowsTheSuggestion()
    {
        var advice = PriceAdvisor.Suggest(
            Input(stock: 600, avgDaily: 10, lastAccepted: Now.AddDays(-10)),
            Options(cooldown: 7),
            Now);

        advice.ShouldNotBeNull();
    }

    [Fact]
    public void Suggest_NoSalesMeansNoSuggestion()
    {
        PriceAdvisor.Suggest(Input(stock: 600, avgDaily: 0), Options(), Now).ShouldBeNull();
    }

    [Fact]
    public void ValidateChange_RefusesAChangeBeyondTheMaximum()
    {
        var violation = PriceAdvisor.ValidateChange(1_000_000m, 700_000m, null, Options(maxChange: 15m));

        violation.ShouldNotBeNull();
        violation!.ShouldContain("سقف مجاز");
    }

    [Fact]
    public void ValidateChange_RefusesAPriceBelowTheMarginFloor()
    {
        var violation = PriceAdvisor.ValidateChange(1_000_000m, 900_000m, 800_000m, Options(maxChange: 15m, minMargin: 30m));

        violation.ShouldNotBeNull();
        violation!.ShouldContain("حاشیه سود");
    }

    [Fact]
    public void ValidateChange_AcceptsAChangeInsideTheGuardrails()
    {
        PriceAdvisor.ValidateChange(1_000_000m, 950_000m, 500_000m, Options()).ShouldBeNull();
    }

    [Fact]
    public void ValidateChange_RefusesANonDecreasingPrice()
    {
        PriceAdvisor.ValidateChange(1_000_000m, 1_100_000m, null, Options()).ShouldNotBeNull();
        PriceAdvisor.ValidateChange(1_000_000m, 1_000_000m, null, Options()).ShouldNotBeNull();
    }

    [Fact]
    public void ValidateCooldown_RefusesWithinTheWindow()
    {
        PriceAdvisor.ValidateCooldown(Now.AddDays(-1), 7, Now).ShouldNotBeNull();
        PriceAdvisor.ValidateCooldown(Now.AddDays(-8), 7, Now).ShouldBeNull();
        PriceAdvisor.ValidateCooldown(null, 7, Now).ShouldBeNull();
    }
}
