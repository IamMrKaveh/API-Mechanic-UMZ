namespace Application.Pricing.Features.Shared;

public sealed record PriceSuggestionDto
{
    public Guid Id { get; init; }
    public Guid VariantId { get; init; }
    public string Sku { get; init; } = string.Empty;
    public string ProductName { get; init; } = string.Empty;
    public decimal CurrentPrice { get; init; }
    public decimal SuggestedPrice { get; init; }
    public decimal ChangePercent { get; init; }
    public string Status { get; init; } = string.Empty;
    public string Explanation { get; init; } = string.Empty;
    public decimal AverageDailySales { get; init; }
    public decimal StockCoverDays { get; init; }
    public int SalesWindowDays { get; init; }
    public decimal? UnitCost { get; init; }
    public Guid? CampaignId { get; init; }
    public string? RejectionReason { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? DecidedAt { get; init; }
}

public sealed record PriceSignalDto
{
    public Guid VariantId { get; init; }
    public string Sku { get; init; } = string.Empty;
    public string ProductName { get; init; } = string.Empty;
    public decimal CurrentPrice { get; init; }
    public decimal AverageDailySales { get; init; }
    public int AvailableStock { get; init; }
    public decimal? UnitCost { get; init; }
    public DateTime? LastAcceptedChangeAt { get; init; }
}
