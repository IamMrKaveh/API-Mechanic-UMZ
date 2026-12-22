using Domain.Media.ValueObjects;
using Domain.Review.ValueObjects;

namespace Domain.Review.Entities;

public sealed class ReviewMedia : Entity<ReviewMediaId>
{
    public ReviewId ReviewId { get; private init; } = default!;
    public MediaId MediaId { get; private init; } = default!;
    public int SortOrder { get; private set; }
    public DateTime CreatedAt { get; private init; }

    private ReviewMedia()
    { }

    private ReviewMedia(ReviewMediaId id, ReviewId reviewId, MediaId mediaId, int sortOrder) : base(id)
    {
        ReviewId = reviewId;
        MediaId = mediaId;
        SortOrder = sortOrder;
        CreatedAt = DateTime.UtcNow;
    }

    internal static ReviewMedia Create(ReviewId reviewId, MediaId mediaId, int sortOrder)
    {
        Guard.Against.Null(reviewId, nameof(reviewId));
        Guard.Against.Null(mediaId, nameof(mediaId));

        return new ReviewMedia(ReviewMediaId.NewId(), reviewId, mediaId, sortOrder);
    }
}
