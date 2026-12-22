using Application.Media.Contracts;
using Application.Review.Features.Shared;
using Domain.Media.ValueObjects;
using Domain.Review.Interfaces;
using Domain.Review.ValueObjects;
using Domain.User.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.ProductQnA.Features.Commands.UploadReviewMedia;

public sealed record UploadReviewMediaCommand(
    Guid ReviewId,
    Stream FileStream,
    string FileName,
    string ContentType,
    long FileSize) : ICommand<ReviewMediaDto>;

public sealed class UploadReviewMediaHandler(
    IReviewRepository reviewRepository,
    IMediaService mediaService,
    IUnitOfWork unitOfWork,
    ICurrentUserService currentUser,
    IFeatureManager featureManager)
    : ICommandHandler<UploadReviewMediaCommand, ReviewMediaDto>
{
    private const int MaxMediaPerReview = 5;
    private const long MaxFileSize = 5 * 1024 * 1024;
    private static readonly HashSet<string> AllowedContentTypes =
        new(StringComparer.OrdinalIgnoreCase) { "image/jpeg", "image/png", "image/webp" };

    public async Task<ServiceResult<ReviewMediaDto>> Handle(
        UploadReviewMediaCommand request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.ProductQnA))
            return ServiceResult<ReviewMediaDto>.Failure("پرسش و پاسخ محصول غیرفعال است.");

        if (currentUser.UserId is null)
            return ServiceResult<ReviewMediaDto>.Unauthorized("برای آپلود تصویر ابتدا وارد شوید.");

        if (!AllowedContentTypes.Contains(request.ContentType))
            return ServiceResult<ReviewMediaDto>.Validation("فقط تصاویر jpeg، png و webp مجاز هستند.");

        if (request.FileSize <= 0 || request.FileSize > MaxFileSize)
            return ServiceResult<ReviewMediaDto>.Validation("حجم تصویر نمی‌تواند بیش از ۵ مگابایت باشد.");

        var review = await reviewRepository.GetByIdWithMediaAsync(
            ReviewId.From(request.ReviewId), ct);
        if (review is null)
            return ServiceResult<ReviewMediaDto>.NotFound("نظر یافت نشد.");

        var userId = UserId.From(currentUser.UserId.Value);
        if (!currentUser.IsAdmin && review.UserId != userId)
            return ServiceResult<ReviewMediaDto>.Forbidden("دسترسی به منابع کاربر دیگر مجاز نیست.");

        if (review.Media.Count >= MaxMediaPerReview)
            return ServiceResult<ReviewMediaDto>.Failure("حداکثر ۵ تصویر برای هر نظر مجاز است.");

        var filePath = FilePath.CreateForUpload("Review", request.FileName);
        var fileSize = FileSize.Create(request.FileSize);
        var uploadResult = await mediaService.UploadAsync(
            request.FileStream,
            filePath,
            fileSize,
            "Review",
            review.Id.Value,
            isPrimary: false,
            altText: null,
            ct);

        if (uploadResult.IsFailure)
            return ServiceResult<ReviewMediaDto>.Failure(uploadResult.Error);

        var mediaId = MediaId.From(uploadResult.Value.Id);
        var attached = review.AttachMedia(mediaId);
        reviewRepository.Update(review);
        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<ReviewMediaDto>.Success(new ReviewMediaDto
        {
            MediaId = mediaId.Value,
            Url = uploadResult.Value.PublicUrl ?? uploadResult.Value.FilePath,
            SortOrder = attached.SortOrder
        });
    }
}
