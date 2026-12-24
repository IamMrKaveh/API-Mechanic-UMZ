using Domain.Risk.Entities;
using Domain.Risk.Rules;
using Domain.Risk.Services;
using SharedKernel.Exceptions;

namespace Tests.Phase3.Risk;

public class RiskRuleTests
{
    private static readonly DateTime Now = new(2026, 12, 24, 9, 0, 0, DateTimeKind.Utc);

    private static OrderRiskContext Context(
        decimal orderAmount = 1_000_000m,
        DateTime? accountCreatedAt = null,
        int priorOrderCount = 5,
        int ordersInVelocityWindow = 0,
        int failedPaymentCount = 0,
        bool addressChanged = false,
        int sameIpDistinctUsers = 0,
        int sameIpOrders = 0,
        bool hasUserAgent = true,
        decimal? previousAverage = null,
        OrderRiskThresholds? thresholds = null)
        => new()
        {
            OrderId = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            OrderAmount = orderAmount,
            ItemsCount = 1,
            OrderCreatedAt = Now,
            AccountCreatedAt = accountCreatedAt ?? Now.AddDays(-365),
            PriorOrderCount = priorOrderCount,
            OrdersInVelocityWindow = ordersInVelocityWindow,
            FailedPaymentCount = failedPaymentCount,
            AddressChanged = addressChanged,
            SameIpDistinctUsersInWindow = sameIpDistinctUsers,
            SameIpOrdersInWindow = sameIpOrders,
            HasUserAgent = hasUserAgent,
            PreviousOrdersAverageAmount = previousAverage,
            Thresholds = thresholds ?? new OrderRiskThresholds()
        };

    [Fact]
    public async Task NewAccountHighValue_TriggersForANewAccountWithALargeOrder()
    {
        var rule = new NewAccountHighValueRule();

        var triggered = await rule.EvaluateAsync(Context(orderAmount: 5_000_000m, accountCreatedAt: Now.AddDays(-3)));
        var exactAmount = await rule.EvaluateAsync(Context(orderAmount: 5_000_000m, accountCreatedAt: Now.AddDays(-3)));
        var belowAmount = await rule.EvaluateAsync(Context(orderAmount: 4_999_999m, accountCreatedAt: Now.AddDays(-3)));
        var oldAccount = await rule.EvaluateAsync(Context(orderAmount: 9_000_000m, accountCreatedAt: Now.AddDays(-8)));
        var boundaryAge = await rule.EvaluateAsync(Context(orderAmount: 9_000_000m, accountCreatedAt: Now.AddDays(-7)));

        triggered.IsTriggered.ShouldBeTrue();
        triggered.Points.ShouldBe(NewAccountHighValueRule.Points);
        triggered.RuleName.ShouldBe(NewAccountHighValueRule.Name);
        triggered.Description.ShouldNotBeNullOrWhiteSpace();
        exactAmount.IsTriggered.ShouldBeTrue();
        belowAmount.IsTriggered.ShouldBeFalse();
        oldAccount.IsTriggered.ShouldBeFalse();
        boundaryAge.IsTriggered.ShouldBeFalse();
    }

    [Fact]
    public async Task NewAccountHighValue_DoesNotTriggerWithoutAnAccountCreationDate()
    {
        var rule = new NewAccountHighValueRule();
        var context = Context(orderAmount: 9_000_000m) with { AccountCreatedAt = null };

        var result = await rule.EvaluateAsync(context);

        result.IsTriggered.ShouldBeFalse();
    }

    [Fact]
    public async Task OrderVelocity_ScalesPointsAtTheHighThreshold()
    {
        var rule = new OrderVelocityRule();

        var below = await rule.EvaluateAsync(Context(ordersInVelocityWindow: 2));
        var standard = await rule.EvaluateAsync(Context(ordersInVelocityWindow: 3));
        var high = await rule.EvaluateAsync(Context(ordersInVelocityWindow: 5));

        below.IsTriggered.ShouldBeFalse();
        standard.IsTriggered.ShouldBeTrue();
        standard.Points.ShouldBe(OrderVelocityRule.StandardPoints);
        high.IsTriggered.ShouldBeTrue();
        high.Points.ShouldBe(OrderVelocityRule.HighPoints);
    }

    [Fact]
    public async Task PaymentFailureHistory_TriggersAtTheConfiguredThreshold()
    {
        var rule = new PaymentFailureRule();

        var oneFailure = await rule.EvaluateAsync(Context(failedPaymentCount: 1));
        var twoFailures = await rule.EvaluateAsync(Context(failedPaymentCount: 2));

        oneFailure.IsTriggered.ShouldBeFalse();
        twoFailures.IsTriggered.ShouldBeTrue();
        twoFailures.Points.ShouldBe(PaymentFailureRule.Points);
    }

    [Fact]
    public async Task AddressChanged_RequiresAPriorOrder()
    {
        var rule = new AddressChangeRule();

        var firstOrder = await rule.EvaluateAsync(Context(priorOrderCount: 0, addressChanged: true));
        var changed = await rule.EvaluateAsync(Context(priorOrderCount: 1, addressChanged: true));
        var unchanged = await rule.EvaluateAsync(Context(priorOrderCount: 1, addressChanged: false));

        firstOrder.IsTriggered.ShouldBeFalse();
        changed.IsTriggered.ShouldBeTrue();
        changed.Points.ShouldBe(AddressChangeRule.Points);
        unchanged.IsTriggered.ShouldBeFalse();
    }

    [Fact]
    public async Task SharedIpVelocity_TriggersWhenSeveralUsersShareTheSameIp()
    {
        var rule = new SharedIpRule();

        var single = await rule.EvaluateAsync(Context(sameIpDistinctUsers: 1, sameIpOrders: 1));
        var shared = await rule.EvaluateAsync(Context(sameIpDistinctUsers: 2, sameIpOrders: 3));

        single.IsTriggered.ShouldBeFalse();
        shared.IsTriggered.ShouldBeTrue();
        shared.Points.ShouldBe(SharedIpRule.Points);
        shared.Description.ShouldContain("2");
    }

    [Fact]
    public async Task UnusualOrderAmount_RequiresASignificantPreviousAverageAndAMultiple()
    {
        var rule = new UnusualOrderAmountRule();

        var noHistory = await rule.EvaluateAsync(Context(orderAmount: 50_000_000m));
        var tinyAverage = await rule.EvaluateAsync(Context(orderAmount: 50_000_000m, previousAverage: 400_000m));
        var justBelow = await rule.EvaluateAsync(Context(orderAmount: 4_999_999m, previousAverage: 1_000_000m));
        var multiple = await rule.EvaluateAsync(Context(orderAmount: 5_000_000m, previousAverage: 1_000_000m));

        noHistory.IsTriggered.ShouldBeFalse();
        tinyAverage.IsTriggered.ShouldBeFalse();
        justBelow.IsTriggered.ShouldBeFalse();
        multiple.IsTriggered.ShouldBeTrue();
        multiple.Points.ShouldBe(UnusualOrderAmountRule.Points);
    }

    [Fact]
    public async Task MissingUserAgent_TriggersOnlyWhenTheUserAgentWasNotCaptured()
    {
        var rule = new MissingUserAgentRule();

        var present = await rule.EvaluateAsync(Context(hasUserAgent: true));
        var missing = await rule.EvaluateAsync(Context(hasUserAgent: false));

        present.IsTriggered.ShouldBeFalse();
        missing.IsTriggered.ShouldBeTrue();
        missing.Points.ShouldBe(MissingUserAgentRule.Points);
    }

    [Fact]
    public async Task Rules_HonourConfiguredThresholds()
    {
        var thresholds = new OrderRiskThresholds
        {
            VelocityOrderThreshold = 1,
            VelocityHighOrderThreshold = 2,
            PaymentFailureThreshold = 1
        };
        var context = Context(ordersInVelocityWindow: 1, failedPaymentCount: 1, thresholds: thresholds);

        var velocity = await new OrderVelocityRule().EvaluateAsync(context);
        var payment = await new PaymentFailureRule().EvaluateAsync(context);

        velocity.IsTriggered.ShouldBeTrue();
        velocity.Points.ShouldBe(OrderVelocityRule.StandardPoints);
        payment.IsTriggered.ShouldBeTrue();
    }

    [Fact]
    public async Task AllRules_ProduceTheSameScoreForTheSameContext()
    {
        var rules = new IOrderRiskRule[]
        {
            new NewAccountHighValueRule(),
            new OrderVelocityRule(),
            new PaymentFailureRule(),
            new AddressChangeRule(),
            new SharedIpRule(),
            new UnusualOrderAmountRule(),
            new MissingUserAgentRule()
        };
        var context = Context(
            orderAmount: 6_000_000m,
            accountCreatedAt: Now.AddDays(-2),
            priorOrderCount: 3,
            ordersInVelocityWindow: 5,
            failedPaymentCount: 2,
            addressChanged: true,
            sameIpDistinctUsers: 2,
            sameIpOrders: 4,
            hasUserAgent: false,
            previousAverage: 1_000_000m);

        var first = await EvaluateAll(rules, context);
        var second = await EvaluateAll(rules, context);

        first.Select(r => (r.RuleName, r.Points)).ShouldBe(second.Select(r => (r.RuleName, r.Points)));
        first.Where(r => r.IsTriggered).Select(r => r.RuleName).ShouldBe(
        [
            NewAccountHighValueRule.Name,
            OrderVelocityRule.Name,
            PaymentFailureRule.Name,
            AddressChangeRule.Name,
            SharedIpRule.Name,
            UnusualOrderAmountRule.Name,
            MissingUserAgentRule.Name
        ]);
        OrderRiskScorer.Score(first).Score.ShouldBe(OrderRiskScorer.Score(second).Score);
    }

    [Fact]
    public void Scorer_SumsOnlyTriggeredRulesAndBuildsFactors()
    {
        var results = new[]
        {
            OrderRiskRuleResult.Triggered("A", "عامل الف", 25, "توضیح الف"),
            OrderRiskRuleResult.NotTriggered("B"),
            OrderRiskRuleResult.Triggered("C", "عامل ج", 20, "توضیح ج")
        };

        var score = OrderRiskScorer.Score(results);

        score.Score.ShouldBe(45);
        score.Factors.Count.ShouldBe(2);
        score.Factors[0].Code.ShouldBe("A");
        score.Factors[0].Label.ShouldBe("عامل الف");
        score.Factors[0].Points.ShouldBe(25);
        score.Factors[0].Description.ShouldBe("توضیح الف");
        score.Factors[1].Code.ShouldBe("C");
    }

    [Fact]
    public void Scorer_ClampsTheScoreAtOneHundredButKeepsEveryFactor()
    {
        var results = new[]
        {
            OrderRiskRuleResult.Triggered("A", "الف", 30, "a"),
            OrderRiskRuleResult.Triggered("B", "ب", 30, "b"),
            OrderRiskRuleResult.Triggered("C", "ج", 30, "c"),
            OrderRiskRuleResult.Triggered("D", "د", 30, "d")
        };

        var score = OrderRiskScorer.Score(results);

        score.Score.ShouldBe(100);
        score.Factors.Count.ShouldBe(4);
    }

    [Fact]
    public void Scorer_WithNoTriggeredRulesIsZeroAndEmpty()
    {
        var score = OrderRiskScorer.Score([OrderRiskRuleResult.NotTriggered("A")]);

        score.Score.ShouldBe(0);
        score.Factors.ShouldBeEmpty();
    }

    [Fact]
    public void RiskFactor_RequiresCodeLabelAndPositivePoints()
    {
        Should.Throw<DomainException>(() => RiskFactor.Create("", "برچسب", 5, "توضیح"));
        Should.Throw<DomainException>(() => RiskFactor.Create("A", " ", 5, "توضیح"));
        Should.Throw<DomainException>(() => RiskFactor.Create("A", "برچسب", 0, "توضیح"));
        Should.Throw<DomainException>(() => RiskFactor.Create("A", "برچسب", -3, "توضیح"));

        var factor = RiskFactor.Create(" A ", " برچسب ", 5, " توضیح ");

        factor.Code.ShouldBe("A");
        factor.Label.ShouldBe("برچسب");
        factor.Description.ShouldBe("توضیح");
    }

    private static async Task<List<OrderRiskRuleResult>> EvaluateAll(
        IEnumerable<IOrderRiskRule> rules,
        OrderRiskContext context)
    {
        var results = new List<OrderRiskRuleResult>();
        foreach (var rule in rules)
            results.Add(await rule.EvaluateAsync(context));

        return results;
    }
}
