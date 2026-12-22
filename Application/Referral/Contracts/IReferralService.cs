using Domain.User.ValueObjects;

namespace Application.Referral.Contracts;

public interface IReferralService
{
    Task TryRegisterAsync(string? referralCode, UserId refereeUserId, CancellationToken ct = default);
}
