using Domain.Order.ValueObjects;
using Domain.Risk.Aggregates;
using Domain.Risk.Entities;
using Domain.Risk.Enums;
using Domain.Risk.ValueObjects;
using Domain.User.ValueObjects;
using SharedKernel.Exceptions;

namespace Tests.Phase3.Risk;

public class OrderRiskAssessmentTests
{
    private static readonly DateTime Now = new(2026, 12, 24, 9, 0, 0, DateTimeKind.Utc);

    private static OrderRiskAssessment Queued()
        => OrderRiskAssessment.Queue(OrderId.NewId(), UserId.NewId(), Now);

    private static RiskFactor Factor(int points = 25)
        => RiskFactor.Create("NewAccountHighValue", "حساب جدید", points, "توضیح");

    private static OrderRiskAssessment Completed(int score, int threshold = 70)
    {
        var assessment = Queued();
        assessment.Complete(
            ruleScore: score,
            operativeScore: score,
            operativeVersion: OrderRiskAssessment.RulesModelVersion,
            factors: [Factor()],
            featureVector: "1,0,0,0,0,0,0,0.25",
            modelScore: null,
            shadowModelVersion: null,
            holdThreshold: threshold,
            now: Now);

        return assessment;
    }

    [Fact]
    public void Queue_StartsPendingWithoutAttempts()
    {
        var orderId = OrderId.NewId();
        var userId = UserId.NewId();

        var assessment = OrderRiskAssessment.Queue(orderId, userId, Now);

        assessment.OrderId.ShouldBe(orderId);
        assessment.UserId.ShouldBe(userId);
        assessment.Status.ShouldBe(OrderRiskStatus.Pending);
        assessment.Score.ShouldBe(0);
        assessment.RuleScore.ShouldBe(0);
        assessment.ModelScore.ShouldBeNull();
        assessment.ModelVersion.ShouldBe(OrderRiskAssessment.RulesModelVersion);
        assessment.ShadowModelVersion.ShouldBeNull();
        assessment.AttemptCount.ShouldBe(0);
        assessment.LastError.ShouldBeNull();
        assessment.Factors.ShouldBeEmpty();
        assessment.BlocksFulfillment.ShouldBeFalse();
        assessment.CreatedAt.ShouldBe(Now);
        assessment.UpdatedAt.ShouldBe(Now);
    }

    [Fact]
    public void Queue_RequiresOrderAndUser()
    {
        Should.Throw<DomainException>(() => OrderRiskAssessment.Queue(null!, UserId.NewId(), Now));
        Should.Throw<DomainException>(() => OrderRiskAssessment.Queue(OrderId.NewId(), null!, Now));
    }

    [Fact]
    public void Complete_BelowThreshold_ClearsTheOrder()
    {
        var assessment = Queued();

        assessment.Complete(
            ruleScore: 45,
            operativeScore: 45,
            operativeVersion: OrderRiskAssessment.RulesModelVersion,
            factors: [Factor()],
            featureVector: "1,0,0,0,0,0,0,0.45",
            modelScore: 38,
            shadowModelVersion: "model-v1",
            holdThreshold: 70,
            now: Now.AddMinutes(1));

        assessment.Status.ShouldBe(OrderRiskStatus.Cleared);
        assessment.Score.ShouldBe(45);
        assessment.RuleScore.ShouldBe(45);
        assessment.ModelScore.ShouldBe(38);
        assessment.ShadowModelVersion.ShouldBe("model-v1");
        assessment.ModelVersion.ShouldBe(OrderRiskAssessment.RulesModelVersion);
        assessment.Factors.Count.ShouldBe(1);
        assessment.FeatureVector.ShouldBe("1,0,0,0,0,0,0,0.45");
        assessment.AttemptCount.ShouldBe(1);
        assessment.LastError.ShouldBeNull();
        assessment.BlocksFulfillment.ShouldBeFalse();
        assessment.UpdatedAt.ShouldBe(Now.AddMinutes(1));
    }

    [Fact]
    public void Complete_AtOrAboveThreshold_HoldsTheOrder()
    {
        var atThreshold = Completed(score: 70);
        var aboveThreshold = Completed(score: 85);

        atThreshold.Status.ShouldBe(OrderRiskStatus.Held);
        atThreshold.BlocksFulfillment.ShouldBeTrue();
        aboveThreshold.Status.ShouldBe(OrderRiskStatus.Held);
        aboveThreshold.BlocksFulfillment.ShouldBeTrue();
    }

    [Fact]
    public void Complete_ClearsAPreviousFailure()
    {
        var assessment = Queued();
        assessment.RecordFailure("boom", Now.AddMinutes(1));

        assessment.Complete(10, 10, OrderRiskAssessment.RulesModelVersion, [], "0,0,0,0,0,0,0,0", null, null, 70, Now.AddMinutes(2));

        assessment.AttemptCount.ShouldBe(2);
        assessment.LastError.ShouldBeNull();
        assessment.Status.ShouldBe(OrderRiskStatus.Cleared);
    }

    [Fact]
    public void Complete_ValidatesScoresAndVersion()
    {
        var assessment = Queued();

        Should.Throw<DomainException>(() => assessment.Complete(-1, 0, "rules-v1", [], "", null, null, 70, Now));
        Should.Throw<DomainException>(() => assessment.Complete(101, 0, "rules-v1", [], "", null, null, 70, Now));
        Should.Throw<DomainException>(() => assessment.Complete(0, -1, "rules-v1", [], "", null, null, 70, Now));
        Should.Throw<DomainException>(() => assessment.Complete(0, 101, "rules-v1", [], "", null, null, 70, Now));
        Should.Throw<DomainException>(() => assessment.Complete(0, 0, "rules-v1", [], "", 101, null, 70, Now));
        Should.Throw<DomainException>(() => assessment.Complete(0, 0, "rules-v1", [], "", null, null, 101, Now));
        Should.Throw<DomainException>(() => assessment.Complete(0, 0, " ", [], "", null, null, 70, Now));

        assessment.Status.ShouldBe(OrderRiskStatus.Pending);
    }

    [Fact]
    public void Complete_CannotRunTwice()
    {
        var assessment = Completed(score: 45);

        Should.Throw<DomainException>(() =>
            assessment.Complete(10, 10, "rules-v1", [], "", null, null, 70, Now));
    }

    [Fact]
    public void RecordFailure_IncrementsAttemptsAndTruncatesTheMessage()
    {
        var assessment = Queued();
        var longMessage = new string('x', 600);

        assessment.RecordFailure(longMessage, Now.AddMinutes(1));

        assessment.Status.ShouldBe(OrderRiskStatus.Pending);
        assessment.AttemptCount.ShouldBe(1);
        assessment.LastError!.Length.ShouldBe(500);

        assessment.RecordFailure("   ", Now.AddMinutes(2));

        assessment.AttemptCount.ShouldBe(2);
        assessment.LastError.ShouldNotBeNullOrWhiteSpace();
        assessment.UpdatedAt.ShouldBe(Now.AddMinutes(2));
    }

    [Fact]
    public void RecordFailure_CannotRunOnACompletedAssessment()
    {
        var assessment = Completed(score: 45);

        Should.Throw<DomainException>(() => assessment.RecordFailure("late", Now));
    }

    [Fact]
    public void Approve_ReleasesAHeldOrder()
    {
        var assessment = Completed(score: 80);
        var reviewer = Guid.NewGuid();

        assessment.Approve(reviewer, "  بررسی شد  ", Now.AddHours(1));

        assessment.Status.ShouldBe(OrderRiskStatus.Approved);
        assessment.ReviewedBy.ShouldBe(reviewer);
        assessment.ReviewReason.ShouldBe("بررسی شد");
        assessment.ReviewedAt.ShouldBe(Now.AddHours(1));
        assessment.BlocksFulfillment.ShouldBeFalse();
    }

    [Fact]
    public void Approve_WithoutReason_IsAllowedAndStoresNull()
    {
        var assessment = Completed(score: 80);

        assessment.Approve(null, "   ", Now.AddHours(1));

        assessment.Status.ShouldBe(OrderRiskStatus.Approved);
        assessment.ReviewReason.ShouldBeNull();
        assessment.ReviewedBy.ShouldBeNull();
    }

    [Fact]
    public void Reject_RequiresAReasonAndKeepsFulfillmentBlocked()
    {
        var assessment = Completed(score: 80);
        var reviewer = Guid.NewGuid();

        Should.Throw<DomainException>(() => assessment.Reject(reviewer, "   ", Now.AddHours(1)));
        assessment.Status.ShouldBe(OrderRiskStatus.Held);

        assessment.Reject(reviewer, "  الگوی تقلب  ", Now.AddHours(1));

        assessment.Status.ShouldBe(OrderRiskStatus.Rejected);
        assessment.ReviewReason.ShouldBe("الگوی تقلب");
        assessment.ReviewedBy.ShouldBe(reviewer);
        assessment.BlocksFulfillment.ShouldBeTrue();
    }

    [Fact]
    public void Review_IsOnlyPossibleFromHeld()
    {
        var pending = Queued();
        var cleared = Completed(score: 10);
        var approved = Completed(score: 80);
        approved.Approve(Guid.NewGuid(), null, Now);

        Should.Throw<DomainException>(() => pending.Approve(Guid.NewGuid(), null, Now));
        Should.Throw<DomainException>(() => cleared.Approve(Guid.NewGuid(), null, Now));
        Should.Throw<DomainException>(() => cleared.Reject(Guid.NewGuid(), "دلیل", Now));
        Should.Throw<DomainException>(() => approved.Approve(Guid.NewGuid(), null, Now));
        Should.Throw<DomainException>(() => approved.Reject(Guid.NewGuid(), "دلیل", Now));
    }

    [Fact]
    public void Settings_CreateAndUpdate_ValidateRanges()
    {
        var settings = RiskSettings.Create(70, 50, 180, false, Now);

        settings.HoldThreshold.ShouldBe(70);
        settings.MinimumLabelledOutcomes.ShouldBe(50);
        settings.RetentionDays.ShouldBe(180);
        settings.ModelOperative.ShouldBeFalse();
        settings.CreatedAt.ShouldBe(Now);
        settings.UpdatedAt.ShouldBe(Now);

        settings.Update(85, 25, 90, true, Now.AddDays(1));

        settings.HoldThreshold.ShouldBe(85);
        settings.MinimumLabelledOutcomes.ShouldBe(25);
        settings.RetentionDays.ShouldBe(90);
        settings.ModelOperative.ShouldBeTrue();
        settings.UpdatedAt.ShouldBe(Now.AddDays(1));

        Should.Throw<DomainException>(() => RiskSettings.Create(-1, 10, 30, false, Now));
        Should.Throw<DomainException>(() => RiskSettings.Create(101, 10, 30, false, Now));
        Should.Throw<DomainException>(() => RiskSettings.Create(70, 0, 30, false, Now));
        Should.Throw<DomainException>(() => RiskSettings.Create(70, 10, 0, false, Now));
        Should.Throw<DomainException>(() => settings.Update(101, 10, 30, false, Now));
    }

    [Fact]
    public void AssessmentId_IsAStronglyTypedGuid()
    {
        var id = OrderRiskAssessmentId.NewId();

        OrderRiskAssessmentId.From(id.Value).ShouldBe(id);
        ((Guid)id).ShouldBe(id.Value);
    }
}
