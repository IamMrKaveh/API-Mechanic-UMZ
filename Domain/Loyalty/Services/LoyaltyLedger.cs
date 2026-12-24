using Domain.Loyalty.Entities;
using Domain.Loyalty.Enums;

namespace Domain.Loyalty.Services;

public static class LoyaltyLedger
{
    public static int Available(IEnumerable<LoyaltyEntry> entries)
        => entries.Where(e => e.Bucket == PointsBucket.Available).Sum(e => e.Points);

    public static int Pending(IEnumerable<LoyaltyEntry> entries)
        => entries.Where(e => e.Bucket == PointsBucket.Pending).Sum(e => e.Points);

    public static int ExpiringWithin(IEnumerable<LoyaltyEntry> entries, DateTime now, TimeSpan window)
        => entries
            .Where(e => e.Bucket == PointsBucket.Available
                && e.Points > 0
                && e.ExpiresAt.HasValue
                && e.ExpiresAt.Value > now
                && e.ExpiresAt.Value <= now.Add(window))
            .Sum(e => e.Points);

    public static IReadOnlyList<LoyaltyEntry> ExpiredEntries(IEnumerable<LoyaltyEntry> entries, DateTime now)
        => entries
            .Where(e => e.Bucket == PointsBucket.Available
                && e.Points > 0
                && e.ExpiresAt.HasValue
                && e.ExpiresAt.Value <= now)
            .OrderBy(e => e.ExpiresAt)
            .ThenBy(e => e.CreatedAt)
            .ToList();

    public static int EarnedPoints(decimal eligibleAmount, decimal pointValue, decimal multiplier)
    {
        if (eligibleAmount <= 0 || pointValue <= 0 || multiplier <= 0)
            return 0;

        var raw = eligibleAmount / pointValue * multiplier;

        return raw <= 0 ? 0 : (int)Math.Floor(raw);
    }

    public static decimal RedemptionAmount(int points, decimal pointValue)
        => points <= 0 || pointValue <= 0 ? 0m : decimal.Round(points * pointValue, 2, MidpointRounding.AwayFromZero);

    public static int CappedPoints(int requestedPoints, decimal amountAfterDiscounts, decimal pointValue, decimal maxPercentage)
    {
        if (requestedPoints <= 0 || amountAfterDiscounts <= 0 || pointValue <= 0 || maxPercentage <= 0)
            return 0;

        var maxAmount = decimal.Round(amountAfterDiscounts * maxPercentage / 100m, 2, MidpointRounding.AwayFromZero);
        var maxPoints = (int)Math.Floor(maxAmount / pointValue);

        return Math.Min(requestedPoints, Math.Max(maxPoints, 0));
    }
}
