using Application.Referral.Contracts;
using Application.Referral.Options;
using Domain.Referral.Aggregates;
using Domain.Referral.Interfaces;
using Domain.Referral.ValueObjects;
using Domain.User.Interfaces;
using Domain.User.ValueObjects;
using Microsoft.Extensions.Options;
using Microsoft.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;
using SharedContracts.FeatureManagement;

namespace Application.Referral.Services;

public sealed class ReferralService(
    IUserRepository userRepository,
    IReferralRepository referralRepository,
    IFeatureManager featureManager,
    IDateTimeProvider dateTimeProvider,
    IOptions<ReferralOptions> options) : IReferralService
{
    private readonly ReferralOptions _options = options.Value;

    public async Task TryRegisterAsync(string? referralCode, UserId refereeUserId, CancellationToken ct = default)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.ReferralProgram))
            return;

        if (!ReferralCode.TryNormalize(referralCode, out var normalized))
            return;

        if (await referralRepository.ExistsByRefereeUserIdAsync(refereeUserId, ct))
            return;

        var referrer = await userRepository.GetByReferralCodeAsync(normalized, ct);
        if (referrer is null || referrer.Id == refereeUserId)
            return;

        if (await referralRepository.HasRelationBetweenAsync(refereeUserId, referrer.Id, ct))
            return;

        var relation = ReferralRelation.Create(
            referrer.Id, refereeUserId, normalized, dateTimeProvider.UtcNow);
        await referralRepository.AddAsync(relation, ct);
    }
}
