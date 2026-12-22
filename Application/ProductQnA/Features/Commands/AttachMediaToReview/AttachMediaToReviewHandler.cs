using Application.ProductQnA.Features.Shared;
using Application.Review.Features.Shared;
using Domain.Media.Enums;
using Domain.Media.Interfaces;
using Domain.Media.ValueObjects;
using Domain.Review.Interfaces;
using Domain.Review.ValueObjects;
using Domain.User.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.ProductQnA.Features.Commands.AttachMediaToReview;

public sealed record AttachMediaToReviewCommand(Guid ReviewId, Guid MediaId)
    : ICommand<ReviewMediaDto>;

public sealed class AttachMediaToReviewHandler(
    IReviewRepository reviewRepository,
    IMediaRepository mediaRepository,
    IUnitOfWork unitOfWork,
    ICurrentUserService currentUser,
    IFeatureManager featureManager)
    : ICommandHandler<AttachMediaToReviewCommand, ReviewMediaDto>
{
    public async Task<ServiceResult<ReviewMediaDto>> Handle(
        AttachMediaToReviewCommand request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.ProductQnA))
            return ServiceResult<ReviewMediaDto>.Failure("پرسش و پاسخ محصول غیرفعال است.");

        if (currentUser.UserId is null)
            return ServiceResult<ReviewMediaDto>.Unauthorized("برای پیوست رسانه ابتدا وارد شوید.");

        var review = await reviewRepository.GetByIdWithMediaAsync(
            ReviewId.From(request.ReviewId), ct);
        if (review is null)
            return ServiceResult<ReviewMediaDto>.NotFound("نظر یافت نشد.");

        var userId = UserId.From(currentUser.UserId.Value);
        if (!currentUser.IsAdmin && review.UserId != userId)
            return ServiceResult<ReviewMediaDto>.Forbidden("دسترسی به منابع کاربر دیگر مجاز نیست.");

        var media = await mediaRepository.GetByIdAsync(MediaId.From(request.MediaId), ct);
        if (media is null)
            return ServiceResult<ReviewMediaDto>.NotFound("رسانه یافت نشد.");

        if (!string.Equals(media.EntityType, "Review", StringComparison.OrdinalIgnoreCase)
            || media.EntityId != review.Id.Value)
            return ServiceResult<ReviewMediaDto>.Forbidden("رسانه متعلق به این نظر نیست.");

        if (media.ScanStatus != MediaScanStatus.Clean)
            return ServiceResult<ReviewMediaDto>.Failure("رسانه هنوز اسکن نشده یا آلوده است.");

        var attached = review.AttachMedia(media.Id);
        reviewRepository.Update(review);
        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<ReviewMediaDto>.Success(new ReviewMediaDto
        {
            MediaId = media.Id.Value,
            Url = media.FilePath,
            SortOrder = attached.SortOrder
        });
    }
}
