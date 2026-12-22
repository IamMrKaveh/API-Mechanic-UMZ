using System.ComponentModel.DataAnnotations;

namespace Application.Referral.Options;

public sealed class ReferralOptions
{
    public const string SectionName = "Referral";

    [Range(0, 1000000000)]
    public decimal RewardReferrer { get; init; } = 50000m;

    [Range(0, 1000000000)]
    public decimal RewardReferee { get; init; } = 25000m;

    [Range(0, 90)]
    public int HoldDays { get; init; } = 7;

    [Range(1, 1000)]
    public int MonthlyCap { get; init; } = 5;
}
