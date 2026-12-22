namespace Application.Campaign.Features.Shared;

public sealed record CampaignTargetDto
{
    public string TargetType { get; init; } = string.Empty;
    public Guid TargetId { get; init; }
}

public sealed record CampaignQuotaDto
{
    public Guid VariantId { get; init; }
    public int Quota { get; init; }
    public int Claimed { get; init; }
}

public sealed record CampaignDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string? Description { get; init; }
    public string Status { get; init; } = string.Empty;
    public DateTime StartAt { get; init; }
    public DateTime EndAt { get; init; }
    public int Priority { get; init; }
    public string DiscountType { get; init; } = string.Empty;
    public decimal DiscountValue { get; init; }
    public int? PerUserLimit { get; init; }
    public bool AllowDiscountCodes { get; init; }
    public IReadOnlyList<CampaignTargetDto> Targets { get; init; } = [];
    public IReadOnlyList<CampaignQuotaDto> Quotas { get; init; } = [];
}
