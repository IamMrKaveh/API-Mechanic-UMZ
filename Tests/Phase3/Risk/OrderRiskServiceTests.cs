using Application.Risk.Contracts;
using Application.Risk.Features.Shared;
using Application.Risk.Options;
using Application.Risk.Services;
using Domain.Order.ValueObjects;
using Domain.Risk.Aggregates;
using Domain.Risk.Entities;
using Domain.Risk.Enums;
using Domain.Risk.Interfaces;
using Domain.Risk.Rules;
using Domain.Risk.Services;
using Domain.Risk.ValueObjects;
using Domain.User.ValueObjects;
using Microsoft.Extensions.Options;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Results;
using Tests.TestInfrastructure.Assertions;

namespace Tests.Phase3.Risk;

public class OrderRiskServiceTests : HandlerTestBase
{
    private static readonly DateTime Now = new(2026, 12, 24, 9, 0, 0, DateTimeKind.Utc);

    private readonly IRiskRepository _repository = Substitute.For<IRiskRepository>();
    private readonly IRiskSignalReader _signalReader = Substitute.For<IRiskSignalReader>();
    private readonly IFeatureManager _features = Substitute.For<IFeatureManager>();
    private readonly RiskScoringOptions _options = new();

    public OrderRiskServiceTests()
    {
        SetUtcNow(Now);
        _features.IsEnabledAsync(FeatureFlags.RiskScoring).Returns(true);
    }

    private OrderRiskService Create(params IOrderRiskRule[] rules)
        => new(
            _repository,
            _signalReader,
            rules,
            UnitOfWork,
            DateTimeProvider,
            _features,
            Options.Create(_options));

    private static OrderRiskSignalsDto Signals(Guid? orderId = null, Guid? userId = null) => new()
    {
        OrderId = orderId ?? Guid.NewGuid(),
        UserId = userId ?? Guid.NewGuid(),
        OrderNumber = "ON-100",
        OrderAmount = 6_000_000m,
        ItemsCount = 2,
        OrderCreatedAt = Now,
        AccountCreatedAt = Now.AddDays(-1),
        PriorOrderCount = 2,
        OrdersInVelocityWindow = 1,
        FailedPaymentCount = 0,
        AddressChanged = false,
        SameIpDistinctUsersInWindow = 0,
        SameIpOrdersInWindow = 0,
        HasUserAgent = true,
        PreviousOrdersAverageAmount = 1_000_000m
    };

    private static RiskModel Model(int version = 1, bool operative = false, decimal ruleScoreWeight = 12m, int sampleCount = 40)
    {
        var coefficients = RiskFeatures.FeatureNames
            .Select(name => RiskModelCoefficient.Create(name, name == "rule_score" ? ruleScoreWeight : 0m))
            .ToList();
        var model = RiskModel.Create(version, -1m, coefficients, 0.9m, 0.8m, sampleCount, 10, Now);
        if (operative)
            model.Promote(Now);

        return model;
    }

    private static OrderRiskAssessment HeldAssessment(Guid? orderId = null)
    {
        var assessment = OrderRiskAssessment.Queue(OrderId.From(orderId ?? Guid.NewGuid()), UserId.NewId(), Now);
        assessment.Complete(85, 85, OrderRiskAssessment.RulesModelVersion, [], "", null, null, 70, Now);
        return assessment;
    }

    private static IReadOnlyList<OrderRiskAssessment> Labelled(int count, int rejected)
    {
        var list = new List<OrderRiskAssessment>();
        for (var i = 0; i < count; i++)
        {
            var assessment = OrderRiskAssessment.Queue(OrderId.NewId(), UserId.NewId(), Now);
            var fraud = i < rejected;
            var vector = RiskFeatures.Serialize(
            [
                fraud ? 1m : 0m,
                fraud ? 0.8m : 0.1m,
                fraud ? 0.6m : 0m,
                fraud ? 1m : 0m,
                fraud ? 0.8m : 0m,
                fraud ? 0.9m : 0.1m,
                fraud ? 1m : 0m,
                fraud ? 0.9m : 0.1m
            ]);
            assessment.Complete(80, 80, OrderRiskAssessment.RulesModelVersion, [], vector, null, null, 70, Now);
            if (fraud)
                assessment.Reject(Guid.NewGuid(), "تقلب", Now.AddMinutes(i));
            else
                assessment.Approve(Guid.NewGuid(), null, Now.AddMinutes(i));

            list.Add(assessment);
        }

        return list;
    }

    [Fact]
    public async Task AssessOrderAsync_WhenFlagDisabled_DoesNothing()
    {
        _features.IsEnabledAsync(FeatureFlags.RiskScoring).Returns(false);

        var result = await Create(new TriggeredRule("A", 25)).AssessOrderAsync(Guid.NewGuid(), CancellationToken.None);

        result.ShouldBeSuccess();
        await _signalReader.DidNotReceive().ReadAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        await _repository.DidNotReceive().AddAssessmentAsync(Arg.Any<OrderRiskAssessment>(), Arg.Any<CancellationToken>());
        _repository.DidNotReceive().UpdateAssessment(Arg.Any<OrderRiskAssessment>());
    }

    [Fact]
    public async Task AssessOrderAsync_WithEmptyOrderId_ReturnsValidation()
    {
        var result = await Create(new TriggeredRule("A", 25)).AssessOrderAsync(Guid.Empty, CancellationToken.None);

        result.ShouldFailWith(ErrorCode.Validation);
    }

    [Fact]
    public async Task AssessOrderAsync_WhenSignalsAreMissing_ReturnsNotFound()
    {
        _signalReader.ReadAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((OrderRiskSignalsDto?)null);

        var result = await Create(new TriggeredRule("A", 25)).AssessOrderAsync(Guid.NewGuid(), CancellationToken.None);

        result.ShouldFailWith(ErrorCode.NotFound);
        await _repository.DidNotReceive().AddAssessmentAsync(Arg.Any<OrderRiskAssessment>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AssessOrderAsync_QueuesThenScoresWithTheRulesAndClearsBelowThreshold()
    {
        var signals = Signals();
        _signalReader.ReadAsync(signals.OrderId, Arg.Any<CancellationToken>()).Returns(signals);
        OrderRiskAssessment? added = null;
        _repository.AddAssessmentAsync(Arg.Do<OrderRiskAssessment>(a => added = a), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var result = await Create(new TriggeredRule("A", 25), new TriggeredRule("B", 20), new SilentRule("C"))
            .AssessOrderAsync(signals.OrderId, CancellationToken.None);

        result.ShouldBeSuccess();
        added.ShouldNotBeNull();
        added!.Status.ShouldBe(OrderRiskStatus.Cleared);
        added.Score.ShouldBe(45);
        added.RuleScore.ShouldBe(45);
        added.ModelScore.ShouldBeNull();
        added.ModelVersion.ShouldBe(OrderRiskAssessment.RulesModelVersion);
        added.ShadowModelVersion.ShouldBeNull();
        added.Factors.Select(f => f.Code).ShouldBe(["A", "B"]);
        added.Factors.Sum(f => f.Points).ShouldBe(45);
        added.AttemptCount.ShouldBe(1);
        added.FeatureVector.ShouldNotBeNullOrWhiteSpace();
        RiskFeatures.Deserialize(added.FeatureVector).Length.ShouldBe(RiskFeatures.FeatureNames.Count);
        _repository.Received(1).UpdateAssessment(added);
        await UnitOfWork.Received(2).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AssessOrderAsync_AtOrAboveThreshold_HoldsTheOrder()
    {
        var signals = Signals();
        _signalReader.ReadAsync(signals.OrderId, Arg.Any<CancellationToken>()).Returns(signals);
        _repository.GetSettingsAsync(Arg.Any<CancellationToken>())
            .Returns(RiskSettings.Create(40, 50, 180, false, Now));
        OrderRiskAssessment? added = null;
        _repository.AddAssessmentAsync(Arg.Do<OrderRiskAssessment>(a => added = a), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        await Create(new TriggeredRule("A", 25), new TriggeredRule("B", 20))
            .AssessOrderAsync(signals.OrderId, CancellationToken.None);

        added.ShouldNotBeNull();
        added!.Status.ShouldBe(OrderRiskStatus.Held);
        added.BlocksFulfillment.ShouldBeTrue();
        added.Score.ShouldBe(45);

        _repository.GetAssessmentByOrderAsync(OrderId.From(signals.OrderId), Arg.Any<CancellationToken>())
            .Returns(added);
        (await Create().IsFulfillmentHeldAsync(signals.OrderId, CancellationToken.None)).ShouldBeTrue();
    }

    [Fact]
    public async Task AssessOrderAsync_WhenARuleThrows_FailsOpenAndRecordsTheFailure()
    {
        var signals = Signals();
        _signalReader.ReadAsync(signals.OrderId, Arg.Any<CancellationToken>()).Returns(signals);
        OrderRiskAssessment? added = null;
        _repository.AddAssessmentAsync(Arg.Do<OrderRiskAssessment>(a => added = a), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var result = await Create(new ThrowingRule("kaboom"))
            .AssessOrderAsync(signals.OrderId, CancellationToken.None);

        result.ShouldBeSuccess();
        added.ShouldNotBeNull();
        added!.Status.ShouldBe(OrderRiskStatus.Pending);
        added.AttemptCount.ShouldBe(1);
        added.LastError.ShouldNotBeNull();
        added.LastError!.ShouldContain("kaboom");
        added.BlocksFulfillment.ShouldBeFalse();
        _repository.Received(1).UpdateAssessment(added);
        await _repository.DidNotReceive().GetSettingsAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AssessOrderAsync_WhenCancellationIsRequested_PropagatesInsteadOfFailingOpen()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();
        var signals = Signals();
        _signalReader.ReadAsync(signals.OrderId, Arg.Any<CancellationToken>()).Returns(signals);

        await Should.ThrowAsync<OperationCanceledException>(() =>
            Create(new CancelledRule()).AssessOrderAsync(signals.OrderId, cts.Token));
    }

    [Fact]
    public async Task AssessOrderAsync_WhenAlreadyCompleted_DoesNotReassess()
    {
        var signals = Signals();
        _repository.GetAssessmentByOrderAsync(OrderId.From(signals.OrderId), Arg.Any<CancellationToken>())
            .Returns(HeldAssessment(signals.OrderId));

        var result = await Create(new TriggeredRule("A", 25)).AssessOrderAsync(signals.OrderId, CancellationToken.None);

        result.ShouldBeSuccess();
        await _signalReader.DidNotReceive().ReadAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
        _repository.DidNotReceive().UpdateAssessment(Arg.Any<OrderRiskAssessment>());
    }

    [Fact]
    public async Task AssessOrderAsync_RetriesAPendingAssessmentWithoutAddingANewOne()
    {
        var signals = Signals();
        var pending = OrderRiskAssessment.Queue(OrderId.From(signals.OrderId), UserId.From(signals.UserId), Now);
        pending.RecordFailure("previous failure", Now);
        _repository.GetAssessmentByOrderAsync(OrderId.From(signals.OrderId), Arg.Any<CancellationToken>())
            .Returns(pending);
        _signalReader.ReadAsync(signals.OrderId, Arg.Any<CancellationToken>()).Returns(signals);

        await Create(new TriggeredRule("A", 25)).AssessOrderAsync(signals.OrderId, CancellationToken.None);

        pending.Status.ShouldBe(OrderRiskStatus.Cleared);
        pending.AttemptCount.ShouldBe(2);
        pending.LastError.ShouldBeNull();
        await _repository.DidNotReceive().AddAssessmentAsync(Arg.Any<OrderRiskAssessment>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AssessOrderAsync_WithAShadowModel_KeepsTheRuleScoreOperative()
    {
        var signals = Signals();
        _signalReader.ReadAsync(signals.OrderId, Arg.Any<CancellationToken>()).Returns(signals);
        _repository.GetLatestModelAsync(Arg.Any<CancellationToken>()).Returns(Model(version: 1));
        OrderRiskAssessment? added = null;
        _repository.AddAssessmentAsync(Arg.Do<OrderRiskAssessment>(a => added = a), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        await Create(new TriggeredRule("A", 20)).AssessOrderAsync(signals.OrderId, CancellationToken.None);

        added.ShouldNotBeNull();
        added!.Score.ShouldBe(20);
        added.RuleScore.ShouldBe(20);
        added.ModelScore.ShouldNotBeNull();
        added.ModelVersion.ShouldBe(OrderRiskAssessment.RulesModelVersion);
        added.ShadowModelVersion.ShouldBe("model-v1");
        await _repository.DidNotReceive().GetOperativeModelAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AssessOrderAsync_WithAnOperativeModel_UsesItsScore()
    {
        var signals = Signals();
        _signalReader.ReadAsync(signals.OrderId, Arg.Any<CancellationToken>()).Returns(signals);
        _repository.GetSettingsAsync(Arg.Any<CancellationToken>())
            .Returns(RiskSettings.Create(70, 50, 180, true, Now));
        var model = Model(version: 2, operative: true);
        _repository.GetLatestModelAsync(Arg.Any<CancellationToken>()).Returns(model);
        _repository.GetOperativeModelAsync(Arg.Any<CancellationToken>()).Returns(model);
        OrderRiskAssessment? added = null;
        _repository.AddAssessmentAsync(Arg.Do<OrderRiskAssessment>(a => added = a), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        await Create(new TriggeredRule("A", 20)).AssessOrderAsync(signals.OrderId, CancellationToken.None);

        added.ShouldNotBeNull();
        added!.RuleScore.ShouldBe(20);
        added.ModelVersion.ShouldBe("model-v2");
        added.ShadowModelVersion.ShouldBe("model-v2");
        added.ModelScore.ShouldNotBeNull();
        added.Score.ShouldBe(added.ModelScore!.Value);
        added.Score.ShouldNotBe(20);
    }

    [Fact]
    public async Task AssessOrderAsync_WhenModelOperativeIsSetButNoOperativeModelExists_FallsBackToRules()
    {
        var signals = Signals();
        _signalReader.ReadAsync(signals.OrderId, Arg.Any<CancellationToken>()).Returns(signals);
        _repository.GetSettingsAsync(Arg.Any<CancellationToken>())
            .Returns(RiskSettings.Create(70, 50, 180, true, Now));
        _repository.GetOperativeModelAsync(Arg.Any<CancellationToken>()).Returns((RiskModel?)null);
        OrderRiskAssessment? added = null;
        _repository.AddAssessmentAsync(Arg.Do<OrderRiskAssessment>(a => added = a), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        await Create(new TriggeredRule("A", 20)).AssessOrderAsync(signals.OrderId, CancellationToken.None);

        added!.Score.ShouldBe(20);
        added.ModelVersion.ShouldBe(OrderRiskAssessment.RulesModelVersion);
    }

    [Fact]
    public async Task IsFulfillmentHeldAsync_WhenFlagDisabled_IsAlwaysFalse()
    {
        _features.IsEnabledAsync(FeatureFlags.RiskScoring).Returns(false);
        var orderId = Guid.NewGuid();
        _repository.GetAssessmentByOrderAsync(OrderId.From(orderId), Arg.Any<CancellationToken>())
            .Returns(HeldAssessment(orderId));

        var held = await Create().IsFulfillmentHeldAsync(orderId, CancellationToken.None);

        held.ShouldBeFalse();
        await _repository.DidNotReceive().GetAssessmentByOrderAsync(Arg.Any<OrderId>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(OrderRiskStatus.Held, true)]
    [InlineData(OrderRiskStatus.Rejected, true)]
    [InlineData(OrderRiskStatus.Cleared, false)]
    [InlineData(OrderRiskStatus.Approved, false)]
    [InlineData(OrderRiskStatus.Pending, false)]
    public async Task IsFulfillmentHeldAsync_BlocksOnlyHeldOrRejected(OrderRiskStatus status, bool expected)
    {
        var orderId = Guid.NewGuid();
        var assessment = OrderRiskAssessment.Queue(OrderId.From(orderId), UserId.NewId(), Now);
        switch (status)
        {
            case OrderRiskStatus.Pending:
                break;
            case OrderRiskStatus.Cleared:
                assessment.Complete(10, 10, OrderRiskAssessment.RulesModelVersion, [], "", null, null, 70, Now);
                break;
            case OrderRiskStatus.Held:
                assessment.Complete(80, 80, OrderRiskAssessment.RulesModelVersion, [], "", null, null, 70, Now);
                break;
            case OrderRiskStatus.Approved:
                assessment.Complete(80, 80, OrderRiskAssessment.RulesModelVersion, [], "", null, null, 70, Now);
                assessment.Approve(Guid.NewGuid(), null, Now);
                break;
            case OrderRiskStatus.Rejected:
                assessment.Complete(80, 80, OrderRiskAssessment.RulesModelVersion, [], "", null, null, 70, Now);
                assessment.Reject(Guid.NewGuid(), "تقلب", Now);
                break;
        }

        _repository.GetAssessmentByOrderAsync(OrderId.From(orderId), Arg.Any<CancellationToken>())
            .Returns(assessment);

        (await Create().IsFulfillmentHeldAsync(orderId, CancellationToken.None)).ShouldBe(expected);
    }

    [Fact]
    public async Task IsFulfillmentHeldAsync_WithoutAnAssessment_IsFalse()
    {
        var orderId = Guid.NewGuid();
        _repository.GetAssessmentByOrderAsync(OrderId.From(orderId), Arg.Any<CancellationToken>())
            .Returns((OrderRiskAssessment?)null);

        (await Create().IsFulfillmentHeldAsync(orderId, CancellationToken.None)).ShouldBeFalse();
        (await Create().IsFulfillmentHeldAsync(Guid.Empty, CancellationToken.None)).ShouldBeFalse();
    }

    [Fact]
    public async Task TrainShadowModelAsync_WhenFlagDisabled_Fails()
    {
        _features.IsEnabledAsync(FeatureFlags.RiskScoring).Returns(false);

        var result = await Create().TrainShadowModelAsync(CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public async Task TrainShadowModelAsync_BelowTheMinimum_FailsWithBusinessRule()
    {
        _repository.ListLabelledAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(Labelled(10, 3));

        var result = await Create().TrainShadowModelAsync(CancellationToken.None);

        result.ShouldFailWith(ErrorCode.BusinessRule);
        result.Error!.Message.ShouldContain("10");
        result.Error.Message.ShouldContain("50");
        await _repository.DidNotReceive().AddModelAsync(Arg.Any<RiskModel>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TrainShadowModelAsync_WithASingleClass_FailsWithBusinessRule()
    {
        _options.MinimumLabelledOutcomes = 2;
        _repository.ListLabelledAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(Labelled(6, 0));

        var result = await Create().TrainShadowModelAsync(CancellationToken.None);

        result.ShouldFailWith(ErrorCode.BusinessRule);
        await _repository.DidNotReceive().AddModelAsync(Arg.Any<RiskModel>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TrainShadowModelAsync_WithEnoughLabelledOutcomes_CreatesTheNextVersion()
    {
        _options.MinimumLabelledOutcomes = 10;
        _repository.ListLabelledAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(Labelled(30, 10));
        _repository.GetLatestModelAsync(Arg.Any<CancellationToken>()).Returns(Model(version: 1));
        RiskModel? added = null;
        _repository.AddModelAsync(Arg.Do<RiskModel>(m => added = m), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var result = await Create().TrainShadowModelAsync(CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        added.ShouldNotBeNull();
        added!.VersionNumber.ShouldBe(2);
        added.Label.ShouldBe("model-v2");
        added.Coefficients.Count.ShouldBe(RiskFeatures.FeatureNames.Count);
        added.SampleCount.ShouldBe(30);
        added.FraudSampleCount.ShouldBe(10);
        added.Precision.ShouldBeInRange(0m, 1m);
        added.Recall.ShouldBeInRange(0m, 1m);
        added.IsOperative.ShouldBeFalse();
        added.TrainedAt.ShouldBe(Now);
        result.Value!.Version.ShouldBe(2);
        result.Value.IsOperative.ShouldBeFalse();
        await UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TrainShadowModelAsync_WithoutAPreviousModel_StartsAtVersionOne()
    {
        _options.MinimumLabelledOutcomes = 10;
        _repository.ListLabelledAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(Labelled(30, 10));
        _repository.GetLatestModelAsync(Arg.Any<CancellationToken>()).Returns((RiskModel?)null);
        RiskModel? added = null;
        _repository.AddModelAsync(Arg.Do<RiskModel>(m => added = m), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        await Create().TrainShadowModelAsync(CancellationToken.None);

        added!.VersionNumber.ShouldBe(1);
        added.Label.ShouldBe("model-v1");
    }

    [Fact]
    public async Task TrainShadowModelIfDueAsync_WhenFlagDisabled_Fails()
    {
        _features.IsEnabledAsync(FeatureFlags.RiskScoring).Returns(false);

        var result = await Create().TrainShadowModelIfDueAsync(CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        await _repository.DidNotReceive().CountLabelledAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TrainShadowModelIfDueAsync_BelowTheMinimum_Fails()
    {
        _repository.CountLabelledAsync(Arg.Any<CancellationToken>()).Returns(10);

        var result = await Create().TrainShadowModelIfDueAsync(CancellationToken.None);

        result.ShouldFailWith(ErrorCode.BusinessRule);
    }

    [Fact]
    public async Task TrainShadowModelIfDueAsync_WhenTheModelIsUpToDate_SkipsTraining()
    {
        _options.MinimumLabelledOutcomes = 10;
        _repository.CountLabelledAsync(Arg.Any<CancellationToken>()).Returns(30);
        // A model trained on 40 samples already covers 30 labelled outcomes.
        var latest = Model(version: 1);
        _repository.GetLatestModelAsync(Arg.Any<CancellationToken>()).Returns(latest);

        var result = await Create().TrainShadowModelIfDueAsync(CancellationToken.None);

        result.ShouldFailWith(ErrorCode.BusinessRule);
        await _repository.DidNotReceive().AddModelAsync(Arg.Any<RiskModel>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task TrainShadowModelIfDueAsync_WhenNewLabelsExist_TrainsAModel()
    {
        _options.MinimumLabelledOutcomes = 10;
        _repository.CountLabelledAsync(Arg.Any<CancellationToken>()).Returns(30);
        _repository.GetLatestModelAsync(Arg.Any<CancellationToken>()).Returns(Model(version: 1, sampleCount: 20));
        _repository.ListLabelledAsync(Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(Labelled(30, 10));
        RiskModel? added = null;
        _repository.AddModelAsync(Arg.Do<RiskModel>(m => added = m), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var result = await Create().TrainShadowModelIfDueAsync(CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        added.ShouldNotBeNull();
        added!.VersionNumber.ShouldBe(2);
    }

    [Fact]
    public async Task RetryPendingAsync_WhenFlagDisabled_ReturnsZero()
    {
        _features.IsEnabledAsync(FeatureFlags.RiskScoring).Returns(false);

        var result = await Create().RetryPendingAsync(CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(0);
        await _repository.DidNotReceive().ListPendingAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RetryPendingAsync_ReassessesPendingOrders()
    {
        var signals = Signals();
        var pending = OrderRiskAssessment.Queue(OrderId.From(signals.OrderId), UserId.From(signals.UserId), Now);
        pending.RecordFailure("first failure", Now);
        _repository.ListPendingAsync(Arg.Any<int>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns([pending]);
        _repository.GetAssessmentByOrderAsync(OrderId.From(signals.OrderId), Arg.Any<CancellationToken>())
            .Returns(pending);
        _signalReader.ReadAsync(signals.OrderId, Arg.Any<CancellationToken>()).Returns(signals);

        var result = await Create(new TriggeredRule("A", 25)).RetryPendingAsync(CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(1);
        pending.Status.ShouldBe(OrderRiskStatus.Cleared);
        pending.AttemptCount.ShouldBe(2);
        await _repository.Received(1).ListPendingAsync(
            _options.RetryBatchSize,
            _options.MaxScoringAttempts,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PurgeExpiredAsync_WhenFlagDisabled_ReturnsZero()
    {
        _features.IsEnabledAsync(FeatureFlags.RiskScoring).Returns(false);

        var result = await Create().PurgeExpiredAsync(CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(0);
        await _repository.DidNotReceive().ListExpiredAsync(Arg.Any<DateTime>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PurgeExpiredAsync_UsesTheConfiguredRetentionAndRemovesExpiredAssessments()
    {
        _repository.GetSettingsAsync(Arg.Any<CancellationToken>())
            .Returns(RiskSettings.Create(70, 50, 30, false, Now));
        var expired = HeldAssessment();
        _repository.ListExpiredAsync(Now.AddDays(-30), _options.PurgeBatchSize, Arg.Any<CancellationToken>())
            .Returns([expired]);

        var result = await Create().PurgeExpiredAsync(CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(1);
        _repository.Received(1).RemoveAssessments(Arg.Is<IEnumerable<OrderRiskAssessment>>(items => items != null && items.Contains(expired)));
        await UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PurgeExpiredAsync_WithNoExpiredRows_DoesNotSave()
    {
        _repository.ListExpiredAsync(Arg.Any<DateTime>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns([]);

        var result = await Create().PurgeExpiredAsync(CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(0);
        _repository.DidNotReceive().RemoveAssessments(Arg.Any<IEnumerable<OrderRiskAssessment>>());
        await UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    private sealed class TriggeredRule(string name, int points) : IOrderRiskRule
    {
        public string RuleName => name;

        public Task<OrderRiskRuleResult> EvaluateAsync(OrderRiskContext context, CancellationToken ct = default)
            => Task.FromResult(OrderRiskRuleResult.Triggered(name, $"عامل {name}", points, "توضیح"));
    }

    private sealed class SilentRule(string name) : IOrderRiskRule
    {
        public string RuleName => name;

        public Task<OrderRiskRuleResult> EvaluateAsync(OrderRiskContext context, CancellationToken ct = default)
            => Task.FromResult(OrderRiskRuleResult.NotTriggered(name));
    }

    private sealed class ThrowingRule(string message) : IOrderRiskRule
    {
        public string RuleName => "Throwing";

        public Task<OrderRiskRuleResult> EvaluateAsync(OrderRiskContext context, CancellationToken ct = default)
            => throw new InvalidOperationException(message);
    }

    private sealed class CancelledRule : IOrderRiskRule
    {
        public string RuleName => "Cancelled";

        public Task<OrderRiskRuleResult> EvaluateAsync(OrderRiskContext context, CancellationToken ct = default)
            => throw new OperationCanceledException(ct);
    }
}
