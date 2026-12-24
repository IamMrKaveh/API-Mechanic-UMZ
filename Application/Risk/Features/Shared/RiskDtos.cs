namespace Application.Risk.Features.Shared;

public sealed record RiskFactorDto
{
    public string Code { get; init; } = string.Empty;
    public string Label { get; init; } = string.Empty;
    public int Points { get; init; }
    public string Description { get; init; } = string.Empty;
}

public sealed record OrderRiskAssessmentDto
{
    public Guid Id { get; init; }
    public Guid OrderId { get; init; }
    public string OrderNumber { get; init; } = string.Empty;
    public Guid UserId { get; init; }
    public int Score { get; init; }
    public int RuleScore { get; init; }
    public int? ModelScore { get; init; }
    public string ModelVersion { get; init; } = string.Empty;
    public string? ShadowModelVersion { get; init; }
    public string Status { get; init; } = string.Empty;
    public IReadOnlyList<RiskFactorDto> Factors { get; init; } = [];
    public int AttemptCount { get; init; }
    public string? LastError { get; init; }
    public Guid? ReviewedBy { get; init; }
    public string? ReviewReason { get; init; }
    public DateTime? ReviewedAt { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime UpdatedAt { get; init; }
}

public sealed record RiskSettingsDto
{
    public int HoldThreshold { get; init; }
    public int MinimumLabelledOutcomes { get; init; }
    public int RetentionDays { get; init; }
    public bool ModelOperative { get; init; }
    public DateTime? UpdatedAt { get; init; }
}

public sealed record RiskModelDto
{
    public Guid Id { get; init; }
    public int Version { get; init; }
    public string Label { get; init; } = string.Empty;
    public DateTime TrainedAt { get; init; }
    public DateTime? PromotedAt { get; init; }
    public int SampleCount { get; init; }
    public int FraudSampleCount { get; init; }
    public decimal Precision { get; init; }
    public decimal Recall { get; init; }
    public bool IsOperative { get; init; }
}

public sealed record OrderRiskSignalsDto
{
    public Guid OrderId { get; init; }
    public Guid UserId { get; init; }
    public string OrderNumber { get; init; } = string.Empty;
    public decimal OrderAmount { get; init; }
    public int ItemsCount { get; init; }
    public DateTime OrderCreatedAt { get; init; }
    public DateTime? AccountCreatedAt { get; init; }
    public int PriorOrderCount { get; init; }
    public int OrdersInVelocityWindow { get; init; }
    public int FailedPaymentCount { get; init; }
    public bool AddressChanged { get; init; }
    public int SameIpDistinctUsersInWindow { get; init; }
    public int SameIpOrdersInWindow { get; init; }
    public bool HasUserAgent { get; init; }
    public decimal? PreviousOrdersAverageAmount { get; init; }
}
