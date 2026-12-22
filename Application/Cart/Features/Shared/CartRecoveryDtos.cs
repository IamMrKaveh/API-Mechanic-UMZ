namespace Application.Cart.Features.Shared;

public sealed record EligibleCartDto
{
    public Guid CartId { get; init; }
    public Guid UserId { get; init; }
    public DateTime LastActivityAt { get; init; }
}

public sealed record CartRecoveryBatchResultDto
{
    public int Candidates { get; init; }
    public int NotificationsSent { get; init; }
    public int SmsSent { get; init; }
    public int SmsSkipped { get; init; }
    public int DiscountsIssued { get; init; }
    public int Cancelled { get; init; }
    public int Skipped { get; init; }
}
