using Application.Audit.Contracts;
using Application.Common.Events;
using Application.Risk.Contracts;
using Application.Risk.EventHandlers;
using Application.Risk.Features.Commands;
using Application.Risk.Features.Commands.PromoteRiskModel;
using Application.Risk.Features.Commands.ReviewOrderRisk;
using Application.Risk.Features.Commands.TrainRiskModel;
using Application.Risk.Features.Commands.UpdateRiskSettings;
using Application.Risk.Features.Queries.GetRiskAssessmentById;
using Application.Risk.Features.Queries.GetRiskAssessments;
using Application.Risk.Features.Queries.GetRiskModels;
using Application.Risk.Features.Queries.GetRiskSettings;
using Application.Risk.Features.Shared;
using Application.Risk.Options;
using Application.Risk.Services;
using Domain.Order.Events;
using Domain.Order.ValueObjects;
using Domain.Risk.Aggregates;
using Domain.Risk.Entities;
using Domain.Risk.Enums;
using Domain.Risk.Interfaces;
using Domain.Risk.Services;
using Domain.Risk.ValueObjects;
using Domain.User.ValueObjects;
using FluentValidation.TestHelper;
using Microsoft.Extensions.Options;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Results;
using SharedKernel.ValueObjects;
using Tests.TestInfrastructure.Assertions;

namespace Tests.Phase3.Risk;

public class RiskCommandTests : HandlerTestBase
{
    private static readonly DateTime FixedNow = new(2026, 12, 24, 9, 0, 0, DateTimeKind.Utc);

    private readonly IRiskRepository _repository = Substitute.For<IRiskRepository>();
    private readonly IOrderRiskQueryService _queryService = Substitute.For<IOrderRiskQueryService>();
    private readonly IOrderRiskService _riskService = Substitute.For<IOrderRiskService>();
    private readonly IFeatureManager _features = Substitute.For<IFeatureManager>();
    private readonly RiskScoringOptions _options = new();

    public RiskCommandTests()
    {
        SetUtcNow(FixedNow);
        _features.IsEnabledAsync(FeatureFlags.RiskScoring).Returns(true);
    }

    private static OrderRiskAssessment Assessment(OrderRiskStatus status = OrderRiskStatus.Held)
    {
        var assessment = OrderRiskAssessment.Queue(OrderId.NewId(), UserId.NewId(), FixedNow);
        switch (status)
        {
            case OrderRiskStatus.Pending:
                break;
            case OrderRiskStatus.Cleared:
                assessment.Complete(10, 10, OrderRiskAssessment.RulesModelVersion, [], "", null, null, 70, FixedNow);
                break;
            case OrderRiskStatus.Held:
                assessment.Complete(85, 85, OrderRiskAssessment.RulesModelVersion, [], "", null, null, 70, FixedNow);
                break;
            case OrderRiskStatus.Approved:
                assessment.Complete(85, 85, OrderRiskAssessment.RulesModelVersion, [], "", null, null, 70, FixedNow);
                assessment.Approve(Guid.NewGuid(), null, FixedNow);
                break;
            case OrderRiskStatus.Rejected:
                assessment.Complete(85, 85, OrderRiskAssessment.RulesModelVersion, [], "", null, null, 70, FixedNow);
                assessment.Reject(Guid.NewGuid(), "تقلب", FixedNow);
                break;
        }

        return assessment;
    }

    private static RiskModel Model(int version = 1, bool operative = false)
    {
        var coefficients = RiskFeatures.FeatureNames
            .Select(name => RiskModelCoefficient.Create(name, name == "rule_score" ? 2m : 0m))
            .ToList();
        var model = RiskModel.Create(version, 0m, coefficients, 0.9m, 0.8m, 40, 10, FixedNow);
        if (operative)
            model.Promote(FixedNow);

        return model;
    }

    private ReviewOrderRiskHandler CreateReview() => new(
        _repository,
        UnitOfWork,
        AuditService,
        CurrentUserService,
        _features,
        DateTimeProvider);

    private UpdateRiskSettingsHandler CreateUpdateSettings() => new(
        _repository,
        UnitOfWork,
        AuditService,
        CurrentUserService,
        _features,
        DateTimeProvider,
        Options.Create(_options));

    private PromoteRiskModelHandler CreatePromote() => new(
        _repository,
        UnitOfWork,
        AuditService,
        CurrentUserService,
        _features,
        DateTimeProvider,
        Options.Create(_options));

    [Fact]
    public async Task Review_Approve_ReleasesTheHeldAssessmentAndAudits()
    {
        var reviewer = AuthenticateAs();
        var assessment = Assessment();
        _repository.GetAssessmentByIdAsync(assessment.Id, Arg.Any<CancellationToken>()).Returns(assessment);

        var result = await CreateReview().Handle(
            new ReviewOrderRiskCommand(assessment.Id.Value, true, "  بررسی شد  "),
            CancellationToken.None);

        result.ShouldBeSuccess();
        assessment.Status.ShouldBe(OrderRiskStatus.Approved);
        assessment.ReviewedBy.ShouldBe(reviewer);
        assessment.ReviewReason.ShouldBe("بررسی شد");
        assessment.ReviewedAt.ShouldBe(FixedNow);
        result.Value!.Status.ShouldBe("Approved");
        _repository.Received(1).UpdateAssessment(assessment);
        await UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await AuditService.Received(1).LogAsync(
            "Risk",
            "ApproveOrderRisk",
            Arg.Any<IpAddress>(),
            UserId.From(reviewer),
            "OrderRiskAssessment",
            assessment.Id.Value.ToString(),
            Arg.Is<string?>(details => details != null && details.Contains("Approved")),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Review_Reject_RequiresAReasonAndAudits()
    {
        var reviewer = AuthenticateAs();
        var assessment = Assessment();
        _repository.GetAssessmentByIdAsync(assessment.Id, Arg.Any<CancellationToken>()).Returns(assessment);

        var missingReason = await CreateReview().Handle(
            new ReviewOrderRiskCommand(assessment.Id.Value, false, null),
            CancellationToken.None);

        missingReason.ShouldFailWith(ErrorCode.BusinessRule);
        assessment.Status.ShouldBe(OrderRiskStatus.Held);
        _repository.DidNotReceive().UpdateAssessment(Arg.Any<OrderRiskAssessment>());

        var rejected = await CreateReview().Handle(
            new ReviewOrderRiskCommand(assessment.Id.Value, false, "الگوی مشکوک"),
            CancellationToken.None);

        rejected.ShouldBeSuccess();
        assessment.Status.ShouldBe(OrderRiskStatus.Rejected);
        assessment.BlocksFulfillment.ShouldBeTrue();
        assessment.ReviewReason.ShouldBe("الگوی مشکوک");
        assessment.ReviewedBy.ShouldBe(reviewer);
        await AuditService.Received(1).LogAsync(
            "Risk",
            "RejectOrderRisk",
            Arg.Any<IpAddress>(),
            UserId.From(reviewer),
            "OrderRiskAssessment",
            assessment.Id.Value.ToString(),
            Arg.Is<string?>(details => details != null && details.Contains("Rejected")),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Review_WhenAssessmentIsNotHeld_FailsWithBusinessRule()
    {
        var assessment = Assessment(OrderRiskStatus.Cleared);
        _repository.GetAssessmentByIdAsync(assessment.Id, Arg.Any<CancellationToken>()).Returns(assessment);

        var result = await CreateReview().Handle(
            new ReviewOrderRiskCommand(assessment.Id.Value, true, null),
            CancellationToken.None);

        result.ShouldFailWith(ErrorCode.BusinessRule);
        assessment.Status.ShouldBe(OrderRiskStatus.Cleared);
        _repository.DidNotReceive().UpdateAssessment(Arg.Any<OrderRiskAssessment>());
    }

    [Fact]
    public async Task Review_WhenAssessmentNotFound_ReturnsNotFound()
    {
        _repository.GetAssessmentByIdAsync(Arg.Any<OrderRiskAssessmentId>(), Arg.Any<CancellationToken>())
            .Returns((OrderRiskAssessment?)null);

        var result = await CreateReview().Handle(
            new ReviewOrderRiskCommand(Guid.NewGuid(), true, null),
            CancellationToken.None);

        result.ShouldFailWith(ErrorCode.NotFound);
    }

    [Fact]
    public async Task Review_WhenFlagDisabled_Fails()
    {
        _features.IsEnabledAsync(FeatureFlags.RiskScoring).Returns(false);

        var result = await CreateReview().Handle(
            new ReviewOrderRiskCommand(Guid.NewGuid(), true, null),
            CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        await _repository.DidNotReceive().GetAssessmentByIdAsync(Arg.Any<OrderRiskAssessmentId>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public void ReviewValidator_ValidatesIdAndRejectReason()
    {
        var validator = new ReviewOrderRiskValidator();

        validator.TestValidate(new ReviewOrderRiskCommand(Guid.Empty, true, null))
            .ShouldHaveValidationErrorFor(x => x.AssessmentId);
        validator.TestValidate(new ReviewOrderRiskCommand(Guid.NewGuid(), false, null))
            .ShouldHaveValidationErrorFor(x => x.Reason);
        validator.TestValidate(new ReviewOrderRiskCommand(Guid.NewGuid(), false, "   "))
            .ShouldHaveValidationErrorFor(x => x.Reason);
        validator.TestValidate(new ReviewOrderRiskCommand(Guid.NewGuid(), false, new string('x', 501)))
            .ShouldHaveValidationErrorFor(x => x.Reason);
        validator.TestValidate(new ReviewOrderRiskCommand(Guid.NewGuid(), true, null))
            .ShouldNotHaveAnyValidationErrors();
        validator.TestValidate(new ReviewOrderRiskCommand(Guid.NewGuid(), false, "دلیل"))
            .ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public async Task UpdateSettings_CreatesSettingsWhenNoneExist()
    {
        var admin = AuthenticateAs();
        _repository.GetSettingsAsync(Arg.Any<CancellationToken>()).Returns((RiskSettings?)null);
        RiskSettings? added = null;
        _repository.AddSettingsAsync(Arg.Do<RiskSettings>(s => added = s), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var result = await CreateUpdateSettings().Handle(
            new UpdateRiskSettingsCommand(80, 40, 90, false),
            CancellationToken.None);

        result.ShouldBeSuccess();
        added.ShouldNotBeNull();
        added!.HoldThreshold.ShouldBe(80);
        added.MinimumLabelledOutcomes.ShouldBe(40);
        added.RetentionDays.ShouldBe(90);
        added.ModelOperative.ShouldBeFalse();
        result.Value!.HoldThreshold.ShouldBe(80);
        result.Value.MinimumLabelledOutcomes.ShouldBe(40);
        result.Value.RetentionDays.ShouldBe(90);
        await UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await AuditService.Received(1).LogAsync(
            "Risk",
            "UpdateRiskSettings",
            Arg.Any<IpAddress>(),
            UserId.From(admin),
            "RiskSettings",
            added.Id.Value.ToString(),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateSettings_UpdatesExistingSettingsWithoutAdding()
    {
        var settings = RiskSettings.Create(70, 50, 180, false, FixedNow);
        _repository.GetSettingsAsync(Arg.Any<CancellationToken>()).Returns(settings);

        var result = await CreateUpdateSettings().Handle(
            new UpdateRiskSettingsCommand(65, 20, 365, false),
            CancellationToken.None);

        result.ShouldBeSuccess();
        settings.HoldThreshold.ShouldBe(65);
        settings.MinimumLabelledOutcomes.ShouldBe(20);
        settings.RetentionDays.ShouldBe(365);
        await _repository.DidNotReceive().AddSettingsAsync(Arg.Any<RiskSettings>(), Arg.Any<CancellationToken>());
        await UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateSettings_CannotEnableModelOperativeWithoutAnOperativeModel()
    {
        _repository.GetOperativeModelAsync(Arg.Any<CancellationToken>()).Returns((RiskModel?)null);

        var result = await CreateUpdateSettings().Handle(
            new UpdateRiskSettingsCommand(70, 50, 180, true),
            CancellationToken.None);

        result.ShouldFailWith(ErrorCode.BusinessRule);
        await _repository.DidNotReceive().AddSettingsAsync(Arg.Any<RiskSettings>(), Arg.Any<CancellationToken>());
        await UnitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateSettings_CanEnableModelOperativeWhenAnOperativeModelExists()
    {
        _repository.GetOperativeModelAsync(Arg.Any<CancellationToken>()).Returns(Model(version: 1, operative: true));

        var result = await CreateUpdateSettings().Handle(
            new UpdateRiskSettingsCommand(70, 50, 180, true),
            CancellationToken.None);

        result.ShouldBeSuccess();
        result.Value!.ModelOperative.ShouldBeTrue();
    }

    [Fact]
    public async Task UpdateSettings_WithInvalidDomainValues_FailsWithBusinessRule()
    {
        _repository.GetSettingsAsync(Arg.Any<CancellationToken>()).Returns((RiskSettings?)null);

        var result = await CreateUpdateSettings().Handle(
            new UpdateRiskSettingsCommand(150, 50, 180, false),
            CancellationToken.None);

        result.ShouldFailWith(ErrorCode.BusinessRule);
        await _repository.DidNotReceive().AddSettingsAsync(Arg.Any<RiskSettings>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UpdateSettings_WhenFlagDisabled_Fails()
    {
        _features.IsEnabledAsync(FeatureFlags.RiskScoring).Returns(false);

        var result = await CreateUpdateSettings().Handle(
            new UpdateRiskSettingsCommand(70, 50, 180, false),
            CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        await _repository.DidNotReceive().GetSettingsAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public void UpdateSettingsValidator_ValidatesRanges()
    {
        var validator = new UpdateRiskSettingsValidator();

        validator.TestValidate(new UpdateRiskSettingsCommand(-1, 50, 180, false))
            .ShouldHaveValidationErrorFor(x => x.HoldThreshold);
        validator.TestValidate(new UpdateRiskSettingsCommand(101, 50, 180, false))
            .ShouldHaveValidationErrorFor(x => x.HoldThreshold);
        validator.TestValidate(new UpdateRiskSettingsCommand(70, 0, 180, false))
            .ShouldHaveValidationErrorFor(x => x.MinimumLabelledOutcomes);
        validator.TestValidate(new UpdateRiskSettingsCommand(70, 50, 0, false))
            .ShouldHaveValidationErrorFor(x => x.RetentionDays);
        validator.TestValidate(new UpdateRiskSettingsCommand(0, 1, 1, false))
            .ShouldNotHaveAnyValidationErrors();
        validator.TestValidate(new UpdateRiskSettingsCommand(100, 50, 180, true))
            .ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public async Task Promote_WhenNotFound_ReturnsNotFound()
    {
        _repository.GetModelByIdAsync(Arg.Any<RiskModelId>(), Arg.Any<CancellationToken>())
            .Returns((RiskModel?)null);

        var result = await CreatePromote().Handle(new PromoteRiskModelCommand(Guid.NewGuid()), CancellationToken.None);

        result.ShouldFailWith(ErrorCode.NotFound);
    }

    [Fact]
    public async Task Promote_WhenFlagDisabled_Fails()
    {
        _features.IsEnabledAsync(FeatureFlags.RiskScoring).Returns(false);

        var result = await CreatePromote().Handle(new PromoteRiskModelCommand(Guid.NewGuid()), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        await _repository.DidNotReceive().GetModelByIdAsync(Arg.Any<RiskModelId>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Promote_DemotesThePreviousOperativeModelAndEnablesModelOperative()
    {
        var admin = AuthenticateAs();
        var previous = Model(version: 1, operative: true);
        var target = Model(version: 2);
        _repository.GetModelByIdAsync(target.Id, Arg.Any<CancellationToken>()).Returns(target);
        _repository.ListModelsAsync(Arg.Any<CancellationToken>()).Returns([previous, target]);
        _repository.GetSettingsAsync(Arg.Any<CancellationToken>()).Returns((RiskSettings?)null);
        RiskSettings? addedSettings = null;
        _repository.AddSettingsAsync(Arg.Do<RiskSettings>(s => addedSettings = s), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);

        var result = await CreatePromote().Handle(new PromoteRiskModelCommand(target.Id.Value), CancellationToken.None);

        result.ShouldBeSuccess();
        target.IsOperative.ShouldBeTrue();
        target.PromotedAt.ShouldBe(FixedNow);
        previous.IsOperative.ShouldBeFalse();
        previous.PromotedAt.ShouldBeNull();
        addedSettings.ShouldNotBeNull();
        addedSettings!.ModelOperative.ShouldBeTrue();
        addedSettings.HoldThreshold.ShouldBe(_options.HoldThreshold);
        addedSettings.MinimumLabelledOutcomes.ShouldBe(_options.MinimumLabelledOutcomes);
        addedSettings.RetentionDays.ShouldBe(_options.RetentionDays);
        _repository.Received(1).UpdateModel(target);
        _repository.Received(1).UpdateModel(previous);
        await UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        result.Value!.IsOperative.ShouldBeTrue();
        result.Value.Version.ShouldBe(2);
        await AuditService.Received(1).LogAsync(
            "Risk",
            "PromoteRiskModel",
            Arg.Any<IpAddress>(),
            UserId.From(admin),
            "RiskModel",
            target.Id.Value.ToString(),
            Arg.Is<string?>(details => details != null && details.Contains("version=2")),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Promote_UpdatesExistingSettingsPreservingOtherValues()
    {
        var target = Model(version: 1);
        var settings = RiskSettings.Create(80, 30, 120, false, FixedNow);
        _repository.GetModelByIdAsync(target.Id, Arg.Any<CancellationToken>()).Returns(target);
        _repository.ListModelsAsync(Arg.Any<CancellationToken>()).Returns([target]);
        _repository.GetSettingsAsync(Arg.Any<CancellationToken>()).Returns(settings);

        var result = await CreatePromote().Handle(new PromoteRiskModelCommand(target.Id.Value), CancellationToken.None);

        result.ShouldBeSuccess();
        settings.ModelOperative.ShouldBeTrue();
        settings.HoldThreshold.ShouldBe(80);
        settings.MinimumLabelledOutcomes.ShouldBe(30);
        settings.RetentionDays.ShouldBe(120);
        await _repository.DidNotReceive().AddSettingsAsync(Arg.Any<RiskSettings>(), Arg.Any<CancellationToken>());
        _repository.Received(1).UpdateModel(target);
    }

    [Fact]
    public void PromoteValidator_RequiresAModelId()
    {
        var validator = new PromoteRiskModelValidator();

        validator.TestValidate(new PromoteRiskModelCommand(Guid.Empty))
            .ShouldHaveValidationErrorFor(x => x.ModelId);
        validator.TestValidate(new PromoteRiskModelCommand(Guid.NewGuid()))
            .ShouldNotHaveAnyValidationErrors();
    }

    [Fact]
    public async Task TrainCommand_DelegatesToTheRiskService()
    {
        var dto = new RiskModelDto { Id = Guid.NewGuid(), Version = 1, Label = "model-v1" };
        _riskService.TrainShadowModelAsync(Arg.Any<CancellationToken>())
            .Returns(ServiceResult<RiskModelDto>.Success(dto));

        var result = await new TrainRiskModelHandler(_riskService).Handle(new TrainRiskModelCommand(), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(dto);
        await _riskService.Received(1).TrainShadowModelAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetAssessments_WhenFlagDisabled_Fails()
    {
        _features.IsEnabledAsync(FeatureFlags.RiskScoring).Returns(false);

        var result = await new GetRiskAssessmentsHandler(_queryService, _features)
            .Handle(new GetRiskAssessmentsQuery(null), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        await _queryService.DidNotReceive().GetAssessmentsAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetAssessments_WithInvalidStatus_ReturnsValidation()
    {
        var result = await new GetRiskAssessmentsHandler(_queryService, _features)
            .Handle(new GetRiskAssessmentsQuery("NotAStatus"), CancellationToken.None);

        result.ShouldFailWith(ErrorCode.Validation);
        await _queryService.DidNotReceive().GetAssessmentsAsync(Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetAssessments_NormalizesTheStatusFilter()
    {
        IReadOnlyList<OrderRiskAssessmentDto> list = [new OrderRiskAssessmentDto { Id = Guid.NewGuid(), Status = "Held" }];
        _queryService.GetAssessmentsAsync("Held", Arg.Any<CancellationToken>()).Returns(list);

        var result = await new GetRiskAssessmentsHandler(_queryService, _features)
            .Handle(new GetRiskAssessmentsQuery(" held "), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(list);
    }

    [Fact]
    public async Task GetAssessments_WithoutStatus_PassesNull()
    {
        _queryService.GetAssessmentsAsync(null, Arg.Any<CancellationToken>()).Returns([]);

        var result = await new GetRiskAssessmentsHandler(_queryService, _features)
            .Handle(new GetRiskAssessmentsQuery(null), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task GetAssessmentById_ReturnsNotFoundWhenMissing()
    {
        _queryService.GetAssessmentByIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns((OrderRiskAssessmentDto?)null);

        var result = await new GetRiskAssessmentByIdHandler(_queryService, _features)
            .Handle(new GetRiskAssessmentByIdQuery(Guid.NewGuid()), CancellationToken.None);

        result.ShouldFailWith(ErrorCode.NotFound);
    }

    [Fact]
    public async Task GetAssessmentById_ReturnsTheAssessment()
    {
        var dto = new OrderRiskAssessmentDto { Id = Guid.NewGuid(), Status = "Held" };
        _queryService.GetAssessmentByIdAsync(dto.Id, Arg.Any<CancellationToken>()).Returns(dto);

        var result = await new GetRiskAssessmentByIdHandler(_queryService, _features)
            .Handle(new GetRiskAssessmentByIdQuery(dto.Id), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(dto);
    }

    [Fact]
    public async Task GetAssessmentById_WhenFlagDisabled_Fails()
    {
        _features.IsEnabledAsync(FeatureFlags.RiskScoring).Returns(false);

        var result = await new GetRiskAssessmentByIdHandler(_queryService, _features)
            .Handle(new GetRiskAssessmentByIdQuery(Guid.NewGuid()), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public async Task GetSettings_ReturnsDefaultsWhenFlagOnAndFailsWhenOff()
    {
        var dto = new RiskSettingsDto { HoldThreshold = 70, MinimumLabelledOutcomes = 50, RetentionDays = 180 };
        _queryService.GetSettingsAsync(Arg.Any<CancellationToken>()).Returns(dto);

        var success = await new GetRiskSettingsHandler(_queryService, _features)
            .Handle(new GetRiskSettingsQuery(), CancellationToken.None);

        success.IsSuccess.ShouldBeTrue();
        success.Value.ShouldBe(dto);

        _features.IsEnabledAsync(FeatureFlags.RiskScoring).Returns(false);
        var disabled = await new GetRiskSettingsHandler(_queryService, _features)
            .Handle(new GetRiskSettingsQuery(), CancellationToken.None);

        disabled.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public async Task GetModels_ReturnsTheModelListAndRespectsTheFlag()
    {
        IReadOnlyList<RiskModelDto> models = [new RiskModelDto { Id = Guid.NewGuid(), Version = 1 }];
        _queryService.GetModelsAsync(Arg.Any<CancellationToken>()).Returns(models);

        var success = await new GetRiskModelsHandler(_queryService, _features)
            .Handle(new GetRiskModelsQuery(), CancellationToken.None);

        success.IsSuccess.ShouldBeTrue();
        success.Value.ShouldBe(models);

        _features.IsEnabledAsync(FeatureFlags.RiskScoring).Returns(false);
        var disabled = await new GetRiskModelsHandler(_queryService, _features)
            .Handle(new GetRiskModelsQuery(), CancellationToken.None);

        disabled.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public async Task OrderCreatedRiskHandler_WhenFlagDisabled_DoesNothing()
    {
        _features.IsEnabledAsync(FeatureFlags.RiskScoring).Returns(false);
        var notification = Notification();

        await new OrderCreatedRiskHandler(_riskService, _features).Handle(notification, CancellationToken.None);

        await _riskService.DidNotReceive().AssessOrderAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task OrderCreatedRiskHandler_WhenFlagEnabled_AssessesTheOrder()
    {
        var notification = Notification();

        await new OrderCreatedRiskHandler(_riskService, _features).Handle(notification, CancellationToken.None);

        await _riskService.Received(1).AssessOrderAsync(
            notification.DomainEvent.OrderId.Value,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public void SignalHasher_ProducesStableLowercaseSha256Hashes()
    {
        var hash = RiskSignalHasher.HashIp("127.0.0.1");

        hash.ShouldNotBeNull();
        hash!.Length.ShouldBe(64);
        hash.ShouldBe(hash.ToLowerInvariant());
        hash.ShouldNotContain("127.0.0.1");
        hash.ShouldBe(RiskSignalHasher.HashIp("  127.0.0.1  "));
        hash.ShouldBe(RiskSignalHasher.Hash("127.0.0.1"));
        RiskSignalHasher.HashUserAgent("Agent/1.0").ShouldBe(RiskSignalHasher.HashUserAgent(" agent/1.0 "));
        RiskSignalHasher.HashIp("10.0.0.1").ShouldNotBe(hash);
        RiskSignalHasher.HashIp(null).ShouldBeNull();
        RiskSignalHasher.HashUserAgent("   ").ShouldBeNull();
        RiskSignalHasher.Hash(null).ShouldBeNull();
    }

    private static DomainEventNotification<OrderCreatedEvent> Notification()
        => new(new OrderCreatedEvent(
            OrderId.NewId(),
            UserId.NewId(),
            OrderNumber.Generate(new DateOnly(2026, 12, 24)),
            1_000_000m,
            "IRT",
            1,
            Guid.NewGuid()));
}
