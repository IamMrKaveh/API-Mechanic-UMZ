namespace Domain.Loyalty.Enums;

public enum LoyaltyEntryReason
{
    Earn = 0,
    Release = 1,
    ReleasePending = 2,
    Redeem = 3,
    Reverse = 4,
    Expire = 5,
    Adjust = 6
}

public enum PointsBucket
{
    Pending = 0,
    Available = 1
}
