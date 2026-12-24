namespace Domain.Risk.Rules;

public sealed record OrderRiskContext
{
    public Guid OrderId { get; init; }
    public Guid UserId { get; init; }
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
    public OrderRiskThresholds Thresholds { get; init; } = new();

    public int AccountAgeDays => AccountCreatedAt.HasValue
        ? Math.Max(0, (int)Math.Floor((OrderCreatedAt - AccountCreatedAt.Value).TotalDays))
        : 0;
}
