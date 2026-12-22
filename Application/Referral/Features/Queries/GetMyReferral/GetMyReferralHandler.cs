using Application.Referral.Features.Shared;
using Domain.Referral.Enums;
using Domain.Referral.Interfaces;
using Domain.Referral.ValueObjects;
using Domain.User.Interfaces;
using Domain.User.ValueObjects;

namespace Application.Referral.Features.Queries.GetMyReferral;

public sealed record GetMyReferralQuery : IQuery<MyReferralDto>;

public sealed class GetMyReferralHandler(
    IUserRepository userRepository,
    IReferralRepository referralRepository,
    ICurrentUserService currentUserService,
    IUnitOfWork unitOfWork)
    : IQueryHandler<GetMyReferralQuery, MyReferralDto>
{
    public async Task<ServiceResult<MyReferralDto>> Handle(GetMyReferralQuery request, CancellationToken ct)
    {
        if (!currentUserService.UserId.HasValue)
            return ServiceResult<MyReferralDto>.Unauthorized("کاربر احراز هویت نشده است.");

        var userId = UserId.From(currentUserService.UserId.Value);
        var user = await userRepository.GetByIdAsync(userId, ct);
        if (user is null)
            return ServiceResult<MyReferralDto>.NotFound("کاربر یافت نشد.");

        if (string.IsNullOrWhiteSpace(user.ReferralCode))
        {
            user.AssignReferralCode(ReferralCode.Generate().Value);
            userRepository.Update(user);
            await unitOfWork.SaveChangesAsync(ct);
        }

        var relations = await referralRepository.ListByReferrerAsync(userId, ct);
        var rewards = relations
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => new ReferralRewardDto
            {
                RefereeUserId = r.RefereeUserId.Value,
                Status = r.Status.ToString(),
                RewardAmount = r.RewardAmount,
                CreatedAt = r.CreatedAt,
                RewardedAt = r.RewardedAt
            })
            .ToList();

        return ServiceResult<MyReferralDto>.Success(new MyReferralDto
        {
            ReferralCode = user.ReferralCode!,
            ReferralLink = $"{currentUserService.FrontendBaseUrl.TrimEnd('/')}/auth?ref={user.ReferralCode}",
            TotalInvited = relations.Count,
            RewardedCount = relations.Count(r => r.Status == ReferralStatus.Rewarded),
            PendingCount = relations.Count(r => r.Status == ReferralStatus.Pending),
            TotalRewardAmount = relations.Where(r => r.Status == ReferralStatus.Rewarded).Sum(r => r.RewardAmount),
            Rewards = rewards
        });
    }
}
