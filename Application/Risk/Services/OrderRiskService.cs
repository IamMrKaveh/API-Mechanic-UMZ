using Application.Risk.Contracts;
using Application.Risk.Features.Commands;
using Application.Risk.Features.Shared;
using Application.Risk.Options;
using Domain.Order.ValueObjects;
using Domain.Risk.Aggregates;
using Domain.Risk.Entities;
using Domain.Risk.Enums;
using Domain.Risk.Interfaces;
using Domain.Risk.Rules;
using Domain.Risk.Services;
using Domain.User.ValueObjects;
using Microsoft.Extensions.Options;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Risk.Services;

public sealed class OrderRiskService(
    IRiskRepository repository,
    IRiskSignalReader signalReader,
    IEnumerable<IOrderRiskRule> rules,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider,
    IFeatureManager featureManager,
    IOptions<RiskScoringOptions> options) : IOrderRiskService
{
    private readonly RiskScoringOptions _options = options.Value;

    public async Task<ServiceResult> AssessOrderAsync(Guid orderId, CancellationToken ct = default)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.RiskScoring))
            return ServiceResult.Success();

        if (orderId == Guid.Empty)
            return ServiceResult.Validation("شناسه سفارش نامعتبر است.");

        var orderKey = OrderId.From(orderId);
        var existing = await repository.GetAssessmentByOrderAsync(orderKey, ct);
        if (existing is not null && existing.Status != OrderRiskStatus.Pending)
            return ServiceResult.Success();

        var signals = await signalReader.ReadAsync(orderId, ct);
        if (signals is null)
            return ServiceResult.NotFound("سفارش برای ارزیابی ریسک یافت نشد.");

        var now = dateTimeProvider.UtcNow;
        var assessment = existing;
        if (assessment is null)
        {
            assessment = OrderRiskAssessment.Queue(orderKey, UserId.From(signals.UserId), now);
            await repository.AddAssessmentAsync(assessment, ct);
            await unitOfWork.SaveChangesAsync(ct);
        }

        var context = BuildContext(signals);
        OrderRiskScore score;

        try
        {
            var results = new List<OrderRiskRuleResult>(rules.Count());
            foreach (var rule in rules)
                results.Add(await rule.EvaluateAsync(context, ct));

            score = OrderRiskScorer.Score(results);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            assessment.RecordFailure(ex.Message, now);
            repository.UpdateAssessment(assessment);
            await unitOfWork.SaveChangesAsync(ct);
            return ServiceResult.Success();
        }

        var settings = await repository.GetSettingsAsync(ct);
        var holdThreshold = settings?.HoldThreshold ?? _options.HoldThreshold;
        var modelOperative = settings?.ModelOperative ?? false;

        var latestModel = await repository.GetLatestModelAsync(ct);
        var operativeModel = modelOperative ? await repository.GetOperativeModelAsync(ct) : null;

        var features = RiskFeatures.Extract(context, score.Score);
        int? modelScore = latestModel is null ? null : RiskModelScorer.Score(latestModel, features);
        var shadowVersion = latestModel?.Label;

        var operativeScore = score.Score;
        var operativeVersion = OrderRiskAssessment.RulesModelVersion;

        if (modelOperative && operativeModel is not null)
        {
            operativeScore = RiskModelScorer.Score(operativeModel, features);
            operativeVersion = operativeModel.Label;
        }

        assessment.Complete(
            score.Score,
            operativeScore,
            operativeVersion,
            score.Factors,
            RiskFeatures.Serialize(features),
            modelScore,
            shadowVersion,
            holdThreshold,
            now);

        repository.UpdateAssessment(assessment);
        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult.Success();
    }

    public async Task<bool> IsFulfillmentHeldAsync(Guid orderId, CancellationToken ct = default)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.RiskScoring))
            return false;

        if (orderId == Guid.Empty)
            return false;

        var assessment = await repository.GetAssessmentByOrderAsync(OrderId.From(orderId), ct);

        return assessment is not null && assessment.BlocksFulfillment;
    }

    public async Task<ServiceResult<RiskModelDto>> TrainShadowModelAsync(CancellationToken ct = default)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.RiskScoring))
            return ServiceResult<RiskModelDto>.Failure("قابلیت امتیازدهی ریسک غیرفعال است.");

        var settings = await repository.GetSettingsAsync(ct);
        var minimum = settings?.MinimumLabelledOutcomes ?? _options.MinimumLabelledOutcomes;

        var labelled = await repository.ListLabelledAsync(_options.ModelTrainingLimit, ct);
        if (labelled.Count < minimum)
        {
            return ServiceResult<RiskModelDto>.Failure(
                $"تعداد تصمیم‌های برچسب‌دار ({labelled.Count}) برای آموزش مدل کمتر از حداقل ({minimum}) است.",
                ErrorType.BusinessRule);
        }

        var samples = labelled
            .Select(a => new RiskTrainingSample(
                a.Id.Value,
                RiskFeatures.Deserialize(a.FeatureVector),
                a.Status == OrderRiskStatus.Rejected,
                a.ReviewedAt ?? a.UpdatedAt))
            .ToList();

        var fit = RiskModelTrainer.Train(samples);
        if (fit is null)
        {
            return ServiceResult<RiskModelDto>.Failure(
                "برای آموزش مدل به تصمیم‌های تأیید و رد هر دو نیاز است.",
                ErrorType.BusinessRule);
        }

        var latest = await repository.GetLatestModelAsync(ct);
        var nextVersion = (latest?.VersionNumber ?? 0) + 1;

        var coefficients = RiskFeatures.FeatureNames
            .Select((name, index) => RiskModelCoefficient.Create(
                name,
                index < fit.Weights.Count ? fit.Weights[index] : 0m))
            .ToList();

        var model = RiskModel.Create(
            nextVersion,
            fit.Intercept,
            coefficients,
            fit.Precision,
            fit.Recall,
            fit.SampleCount,
            fit.FraudSampleCount,
            dateTimeProvider.UtcNow);

        await repository.AddModelAsync(model, ct);
        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<RiskModelDto>.Success(RiskMapper.ToDto(model));
    }

    public async Task<ServiceResult<RiskModelDto>> TrainShadowModelIfDueAsync(CancellationToken ct = default)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.RiskScoring))
            return ServiceResult<RiskModelDto>.Failure("قابلیت امتیازدهی ریسک غیرفعال است.");

        var settings = await repository.GetSettingsAsync(ct);
        var minimum = settings?.MinimumLabelledOutcomes ?? _options.MinimumLabelledOutcomes;
        var labelledCount = await repository.CountLabelledAsync(ct);

        if (labelledCount < minimum)
        {
            return ServiceResult<RiskModelDto>.Failure(
                $"تعداد تصمیم‌های برچسب‌دار ({labelledCount}) برای آموزش مدل کمتر از حداقل ({minimum}) است.",
                ErrorType.BusinessRule);
        }

        var latest = await repository.GetLatestModelAsync(ct);
        if (latest is not null && labelledCount <= latest.SampleCount)
        {
            return ServiceResult<RiskModelDto>.Failure(
                "مدل سایه با داده‌های برچسب‌دار موجود به‌روز است.",
                ErrorType.BusinessRule);
        }

        return await TrainShadowModelAsync(ct);
    }

    public async Task<ServiceResult<int>> RetryPendingAsync(CancellationToken ct = default)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.RiskScoring))
            return ServiceResult<int>.Success(0);

        var pending = await repository.ListPendingAsync(
            _options.RetryBatchSize <= 0 ? 50 : _options.RetryBatchSize,
            _options.MaxScoringAttempts <= 0 ? 5 : _options.MaxScoringAttempts,
            ct);

        var processed = 0;
        foreach (var assessment in pending)
        {
            var result = await AssessOrderAsync(assessment.OrderId.Value, ct);
            if (result.IsSuccess)
                processed++;
        }

        return ServiceResult<int>.Success(processed);
    }

    public async Task<ServiceResult<int>> PurgeExpiredAsync(CancellationToken ct = default)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.RiskScoring))
            return ServiceResult<int>.Success(0);

        var settings = await repository.GetSettingsAsync(ct);
        var retentionDays = settings?.RetentionDays ?? _options.RetentionDays;
        if (retentionDays < 1)
            retentionDays = 1;

        var cutoff = dateTimeProvider.UtcNow.AddDays(-retentionDays);
        var expired = await repository.ListExpiredAsync(
            cutoff,
            _options.PurgeBatchSize <= 0 ? 200 : _options.PurgeBatchSize,
            ct);

        if (expired.Count == 0)
            return ServiceResult<int>.Success(0);

        repository.RemoveAssessments(expired);
        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<int>.Success(expired.Count);
    }

    private OrderRiskContext BuildContext(OrderRiskSignalsDto signals) => new()
    {
        OrderId = signals.OrderId,
        UserId = signals.UserId,
        OrderAmount = signals.OrderAmount,
        ItemsCount = signals.ItemsCount,
        OrderCreatedAt = signals.OrderCreatedAt,
        AccountCreatedAt = signals.AccountCreatedAt,
        PriorOrderCount = signals.PriorOrderCount,
        OrdersInVelocityWindow = signals.OrdersInVelocityWindow,
        FailedPaymentCount = signals.FailedPaymentCount,
        AddressChanged = signals.AddressChanged,
        SameIpDistinctUsersInWindow = signals.SameIpDistinctUsersInWindow,
        SameIpOrdersInWindow = signals.SameIpOrdersInWindow,
        HasUserAgent = signals.HasUserAgent,
        PreviousOrdersAverageAmount = signals.PreviousOrdersAverageAmount,
        Thresholds = _options.ToThresholds()
    };
}
