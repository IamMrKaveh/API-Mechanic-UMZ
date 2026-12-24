using Domain.Order.ValueObjects;
using Domain.Risk.Entities;
using Domain.Risk.Enums;
using Domain.Risk.ValueObjects;
using Domain.User.ValueObjects;
using SharedKernel.Exceptions;

namespace Domain.Risk.Aggregates;

public sealed class OrderRiskAssessment : AggregateRoot<OrderRiskAssessmentId>
{
    public const string RulesModelVersion = "rules-v1";

    private readonly List<RiskFactor> _factors = [];

    private OrderRiskAssessment()
    { }

    public OrderId OrderId { get; private set; } = default!;
    public UserId UserId { get; private set; } = default!;
    public OrderRiskStatus Status { get; private set; }
    public int Score { get; private set; }
    public int RuleScore { get; private set; }
    public int? ModelScore { get; private set; }
    public string ModelVersion { get; private set; } = RulesModelVersion;
    public string? ShadowModelVersion { get; private set; }
    public string FeatureVector { get; private set; } = string.Empty;
    public int AttemptCount { get; private set; }
    public string? LastError { get; private set; }
    public Guid? ReviewedBy { get; private set; }
    public string? ReviewReason { get; private set; }
    public DateTime? ReviewedAt { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public IReadOnlyCollection<RiskFactor> Factors => _factors.AsReadOnly();

    public bool BlocksFulfillment => Status is OrderRiskStatus.Held or OrderRiskStatus.Rejected;

    public static OrderRiskAssessment Queue(OrderId orderId, UserId userId, DateTime now)
    {
        if (orderId is null)
            throw new DomainException("شناسه سفارش برای ارزیابی ریسک الزامی است.");

        if (userId is null)
            throw new DomainException("شناسه کاربر برای ارزیابی ریسک الزامی است.");

        return new OrderRiskAssessment
        {
            Id = OrderRiskAssessmentId.NewId(),
            OrderId = orderId,
            UserId = userId,
            Status = OrderRiskStatus.Pending,
            ModelVersion = RulesModelVersion,
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    public void RecordFailure(string error, DateTime now)
    {
        if (Status != OrderRiskStatus.Pending)
            throw new DomainException("ارزیابی ریسک قبلاً تکمیل شده است.");

        AttemptCount++;
        LastError = string.IsNullOrWhiteSpace(error)
            ? "خطای نامشخص در امتیازدهی ریسک"
            : error.Length > 500 ? error[..500] : error;
        UpdatedAt = now;
        IncrementVersion();
    }

    public void Complete(
        int ruleScore,
        int operativeScore,
        string operativeVersion,
        IReadOnlyCollection<RiskFactor> factors,
        string featureVector,
        int? modelScore,
        string? shadowModelVersion,
        int holdThreshold,
        DateTime now)
    {
        if (Status != OrderRiskStatus.Pending)
            throw new DomainException("ارزیابی ریسک قبلاً تکمیل شده است.");

        if (ruleScore is < 0 or > 100)
            throw new DomainException("امتیاز قاعده ریسک باید بین ۰ تا ۱۰۰ باشد.");

        if (operativeScore is < 0 or > 100)
            throw new DomainException("امتیاز نهایی ریسک باید بین ۰ تا ۱۰۰ باشد.");

        if (holdThreshold is < 0 or > 100)
            throw new DomainException("آستانه نگهداری ریسک باید بین ۰ تا ۱۰۰ باشد.");

        if (modelScore is < 0 or > 100)
            throw new DomainException("امتیاز مدل ریسک باید بین ۰ تا ۱۰۰ باشد.");

        if (string.IsNullOrWhiteSpace(operativeVersion))
            throw new DomainException("نسخه مدل عملیاتی ریسک الزامی است.");

        ArgumentNullException.ThrowIfNull(factors);

        AttemptCount++;
        Score = operativeScore;
        RuleScore = ruleScore;
        ModelScore = modelScore;
        ModelVersion = operativeVersion.Trim();
        ShadowModelVersion = string.IsNullOrWhiteSpace(shadowModelVersion) ? null : shadowModelVersion.Trim();
        FeatureVector = featureVector;
        LastError = null;
        _factors.Clear();
        _factors.AddRange(factors);
        Status = operativeScore >= holdThreshold ? OrderRiskStatus.Held : OrderRiskStatus.Cleared;
        UpdatedAt = now;
        IncrementVersion();
    }

    public void Approve(Guid? reviewedBy, string? reason, DateTime now)
    {
        EnsureAwaitingReview();

        Status = OrderRiskStatus.Approved;
        ReviewedBy = reviewedBy;
        ReviewReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        ReviewedAt = now;
        UpdatedAt = now;
        IncrementVersion();
    }

    public void Reject(Guid? reviewedBy, string reason, DateTime now)
    {
        EnsureAwaitingReview();

        if (string.IsNullOrWhiteSpace(reason))
            throw new DomainException("دلیل رد سفارش مشکوک الزامی است.");

        Status = OrderRiskStatus.Rejected;
        ReviewedBy = reviewedBy;
        ReviewReason = reason.Trim();
        ReviewedAt = now;
        UpdatedAt = now;
        IncrementVersion();
    }

    private void EnsureAwaitingReview()
    {
        if (Status != OrderRiskStatus.Held)
            throw new DomainException("فقط ارزیابی در انتظار بازبینی قابل تصمیم‌گیری است.");
    }
}
