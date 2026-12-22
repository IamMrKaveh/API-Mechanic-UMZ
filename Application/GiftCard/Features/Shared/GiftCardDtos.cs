namespace Application.GiftCard.Features.Shared;

public sealed record RedeemGiftCardResultDto
{
    public decimal Amount { get; init; }
}

public sealed record GiftCardDto
{
    public Guid Id { get; init; }
    public Guid OrderId { get; init; }
    public decimal Amount { get; init; }
    public string Status { get; init; } = string.Empty;
    public DateTime IssuedAt { get; init; }
    public DateTime ExpiresAt { get; init; }
}
