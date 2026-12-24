using Application.Risk.Features.Shared;
using Application.Risk.Options;
using Domain.Risk.Aggregates;
using Domain.Risk.Entities;

namespace Application.Risk.Features.Commands;

public static class RiskMapper
{
    public static RiskFactorDto ToDto(RiskFactor factor) => new()
    {
        Code = factor.Code,
        Label = factor.Label,
        Points = factor.Points,
        Description = factor.Description
    };

    public static OrderRiskAssessmentDto ToDto(OrderRiskAssessment assessment, string orderNumber = "") => new()
    {
        Id = assessment.Id.Value,
        OrderId = assessment.OrderId.Value,
        OrderNumber = orderNumber,
        UserId = assessment.UserId.Value,
        Score = assessment.Score,
        RuleScore = assessment.RuleScore,
        ModelScore = assessment.ModelScore,
        ModelVersion = assessment.ModelVersion,
        ShadowModelVersion = assessment.ShadowModelVersion,
        Status = assessment.Status.ToString(),
        Factors = assessment.Factors.Select(ToDto).ToList(),
        AttemptCount = assessment.AttemptCount,
        LastError = assessment.LastError,
        ReviewedBy = assessment.ReviewedBy,
        ReviewReason = assessment.ReviewReason,
        ReviewedAt = assessment.ReviewedAt,
        CreatedAt = assessment.CreatedAt,
        UpdatedAt = assessment.UpdatedAt
    };

    public static RiskModelDto ToDto(RiskModel model) => new()
    {
        Id = model.Id.Value,
        Version = model.VersionNumber,
        Label = model.Label,
        TrainedAt = model.TrainedAt,
        PromotedAt = model.PromotedAt,
        SampleCount = model.SampleCount,
        FraudSampleCount = model.FraudSampleCount,
        Precision = model.Precision,
        Recall = model.Recall,
        IsOperative = model.IsOperative
    };

    public static RiskSettingsDto ToDto(RiskSettings? settings, RiskScoringOptions defaults) => new()
    {
        HoldThreshold = settings?.HoldThreshold ?? defaults.HoldThreshold,
        MinimumLabelledOutcomes = settings?.MinimumLabelledOutcomes ?? defaults.MinimumLabelledOutcomes,
        RetentionDays = settings?.RetentionDays ?? defaults.RetentionDays,
        ModelOperative = settings?.ModelOperative ?? false,
        UpdatedAt = settings?.UpdatedAt
    };
}
