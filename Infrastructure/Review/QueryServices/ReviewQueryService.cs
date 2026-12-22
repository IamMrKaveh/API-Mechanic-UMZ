using Application.Review.Contracts;
using Application.Review.Features.Queries.AdminReviewStats;
using Application.Review.Features.Shared;
using Domain.Media.Enums;
using Domain.Product.ValueObjects;
using Domain.Review.Aggregates;
using Domain.Review.ValueObjects;
using Domain.User.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Infrastructure.Review.QueryServices;

public sealed class ReviewQueryService(
    DBContext context,
    IUrlResolverService urlResolver,
    IFeatureManager featureManager) : IReviewQueryService
{
    private static readonly HashSet<string> AllowedStatuses =
        new(StringComparer.OrdinalIgnoreCase) { "Pending", "Approved", "Rejected", "All" };

    public async Task<PaginatedResult<ProductReviewDto>> GetApprovedProductReviewsAsync(
        ProductId productId,
        int page,
        int pageSize,
        string sortBy,
        int? minRating,
        bool verifiedOnly,
        UserId? currentUserId,
        CancellationToken ct = default)
    {
        var safePage = page <= 0 ? 1 : page;
        var safeSize = pageSize <= 0 ? 10 : pageSize;

        var query = context.ProductReviews
            .AsNoTracking()
            .Include(r => r.User)
            .Where(r =>
                r.ProductId == productId &&
                !r.IsDeleted &&
                r.User != null &&
                r.User.IsActive &&
                r.Status == ReviewStatus.Approved);

        if (minRating.HasValue && minRating.Value > 0)
        {
            var min = minRating.Value;
            query = query.Where(r => r.Rating.Value >= min);
        }

        if (verifiedOnly)
            query = query.Where(r => r.IsVerifiedPurchase);

        query = sortBy switch
        {
            "HighestRated" => query.OrderByDescending(r => r.Rating.Value).ThenByDescending(r => r.CreatedAt),
            "LowestRated" => query.OrderBy(r => r.Rating.Value).ThenByDescending(r => r.CreatedAt),
            _ => query.OrderByDescending(r => r.CreatedAt)
        };

        var total = await query.CountAsync(ct);

        var entities = await query
            .Skip((safePage - 1) * safeSize)
            .Take(safeSize)
            .ToListAsync(ct);

        var votes = await LoadUserVotesAsync(entities, currentUserId, ct);
        var media = await LoadMediaAsync(entities.Select(r => r.Id).ToList(), ct);
        var items = entities.Select(r => MapToDto(r, votes, media)).ToList();

        return new PaginatedResult<ProductReviewDto>(items, total, safePage, safeSize);
    }

    public async Task<ReviewSummaryDto?> GetProductReviewSummaryAsync(
        ProductId productId,
        CancellationToken ct = default)
    {
        var ratingCounts = await context.ProductReviews
            .AsNoTracking()
            .Where(r =>
                r.ProductId == productId &&
                !r.IsDeleted &&
                r.User != null &&
                r.User.IsActive &&
                r.Status == ReviewStatus.Approved)
            .GroupBy(r => r.Rating.Value)
            .Select(g => new { Rating = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        if (ratingCounts.Count == 0)
            return null;

        var total = ratingCounts.Sum(x => x.Count);
        var avg = total > 0
            ? ratingCounts.Sum(x => (double)x.Rating * x.Count) / total
            : 0d;
        var five = ratingCounts.FirstOrDefault(x => x.Rating == 5)?.Count ?? 0;
        var four = ratingCounts.FirstOrDefault(x => x.Rating == 4)?.Count ?? 0;
        var three = ratingCounts.FirstOrDefault(x => x.Rating == 3)?.Count ?? 0;
        var two = ratingCounts.FirstOrDefault(x => x.Rating == 2)?.Count ?? 0;
        var one = ratingCounts.FirstOrDefault(x => x.Rating == 1)?.Count ?? 0;

        return new ReviewSummaryDto
        {
            ProductId = productId.Value,
            TotalReviews = total,
            TotalCount = total,
            AverageRating = Math.Round(avg, 2),
            FiveStarCount = five,
            FourStarCount = four,
            ThreeStarCount = three,
            TwoStarCount = two,
            OneStarCount = one,
            RatingDistribution = new Dictionary<int, int>
            {
                [5] = five,
                [4] = four,
                [3] = three,
                [2] = two,
                [1] = one
            }
        };
    }

    public async Task<PaginatedResult<ProductReviewDto>> GetReviewsByStatusAsync(
        AdminReviewFilter filter,
        CancellationToken cancellationToken)
    {
        var query = context.ProductReviews
            .AsNoTracking()
            .Include(r => r.Product)
            .Include(r => r.User)
            .Where(r => !r.IsDeleted);

        if (!string.Equals(filter.Status, "All", StringComparison.OrdinalIgnoreCase))
        {
            var statusValue = ReviewStatus.From(filter.Status);
            query = query.Where(r => r.Status == statusValue);
        }

        if (filter.ProductId.HasValue && filter.ProductId.Value != Guid.Empty)
        {
            var pid = ProductId.From(filter.ProductId.Value);
            query = query.Where(r => r.ProductId == pid);
        }

        if (filter.MinRating.HasValue)
        {
            var min = filter.MinRating.Value;
            query = query.Where(r => r.Rating.Value >= min);
        }

        if (filter.DateFrom.HasValue)
        {
            var from = filter.DateFrom.Value.ToUniversalTime();
            query = query.Where(r => r.CreatedAt >= from);
        }

        if (filter.DateTo.HasValue)
        {
            var to = filter.DateTo.Value.ToUniversalTime();
            query = query.Where(r => r.CreatedAt <= to);
        }

        if (!string.IsNullOrWhiteSpace(filter.SearchText))
        {
            var pattern = $"%{filter.SearchText.Trim()}%";
            query = query.Where(r =>
                (r.Title != null && EF.Functions.ILike(r.Title, pattern)) ||
                (r.Comment != null && EF.Functions.ILike(r.Comment, pattern)) ||
                (r.User != null &&
                    ((r.User.FullName.FirstName != null && EF.Functions.ILike(r.User.FullName.FirstName, pattern)) ||
                     (r.User.FullName.LastName != null && EF.Functions.ILike(r.User.FullName.LastName, pattern)))));
        }

        var total = await query.CountAsync(cancellationToken);

        var safePage = filter.Page <= 0 ? 1 : filter.Page;
        var safeSize = filter.PageSize <= 0 ? 10 : filter.PageSize;

        var entities = await query
            .OrderByDescending(r => r.CreatedAt)
            .Skip((safePage - 1) * safeSize)
            .Take(safeSize)
            .ToListAsync(cancellationToken);

        var media = await LoadMediaAsync(entities.Select(r => r.Id).ToList(), cancellationToken);
        var items = entities.Select(r => MapToDto(r, null, media)).ToList();

        return new PaginatedResult<ProductReviewDto>(items, total, safePage, safeSize);
    }

    public async Task<AdminReviewStatsDto> GetAdminReviewStatsAsync(CancellationToken cancellationToken)
    {
        var grouped = await context.ProductReviews
            .AsNoTracking()
            .Where(r => !r.IsDeleted)
            .GroupBy(r => r.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var pending = grouped.FirstOrDefault(g => g.Status == ReviewStatus.Pending)?.Count ?? 0;
        var approved = grouped.FirstOrDefault(g => g.Status == ReviewStatus.Approved)?.Count ?? 0;
        var rejected = grouped.FirstOrDefault(g => g.Status == ReviewStatus.Rejected)?.Count ?? 0;

        return new AdminReviewStatsDto(pending, approved, rejected, pending + approved + rejected);
    }

    public async Task<ProductReviewDto?> GetByIdAsync(
        ReviewId reviewId,
        UserId? currentUserId,
        CancellationToken cancellationToken)
    {
        var review = await context.ProductReviews
            .AsNoTracking()
            .Include(r => r.User)
            .FirstOrDefaultAsync(r => r.Id == reviewId && !r.IsDeleted, cancellationToken);

        if (review is null) return null;

        Dictionary<Guid, string>? votes = null;
        if (currentUserId is not null)
        {
            var vote = await context.Set<Domain.Review.Entities.ReviewVote>()
                .AsNoTracking()
                .Where(v => v.ReviewId == reviewId && v.UserId == currentUserId)
                .Select(v => v.Type)
                .FirstOrDefaultAsync(cancellationToken);

            if (vote != default)
            {
                votes = new Dictionary<Guid, string>
                {
                    [review.Id.Value] = vote.ToString()
                };
            }
        }

        var media = await LoadMediaAsync([review.Id], cancellationToken);
        return MapToDto(review, votes, media);
    }

    public async Task<PaginatedResult<ProductReviewDto>> GetUserReviewsAsync(
        UserId userId,
        int page,
        int pageSize,
        CancellationToken cancellationToken)
    {
        var safePage = page <= 0 ? 1 : page;
        var safeSize = pageSize <= 0 ? 10 : pageSize;

        var query = context.ProductReviews
            .AsNoTracking()
            .Include(r => r.User)
            .Where(r => r.UserId == userId && !r.IsDeleted)
            .OrderByDescending(r => r.CreatedAt);

        var total = await query.CountAsync(cancellationToken);

        var entities = await query
            .Skip((safePage - 1) * safeSize)
            .Take(safeSize)
            .ToListAsync(cancellationToken);

        var media = await LoadMediaAsync(entities.Select(r => r.Id).ToList(), cancellationToken);
        var items = entities.Select(r => MapToDto(r, null, media)).ToList();

        return new PaginatedResult<ProductReviewDto>(items, total, safePage, safeSize);
    }

    private async Task<Dictionary<Guid, List<ReviewMediaDto>>> LoadMediaAsync(
        IReadOnlyCollection<ReviewId> reviewIds,
        CancellationToken ct)
    {
        var result = new Dictionary<Guid, List<ReviewMediaDto>>();
        if (reviewIds.Count == 0)
            return result;

        if (!await featureManager.IsEnabledAsync(FeatureFlags.ProductQnA))
            return result;

        var ids = reviewIds.ToList();
        var rows = await context.ReviewMedias
            .AsNoTracking()
            .Where(rm => ids.Contains(rm.ReviewId))
            .Join(
                context.Medias.AsNoTracking(),
                rm => rm.MediaId,
                m => m.Id,
                (rm, m) => new { rm.ReviewId, rm.MediaId, rm.SortOrder, Media = m })
            .Where(x => x.Media.ScanStatus == MediaScanStatus.Clean && !x.Media.IsDeleted)
            .OrderBy(x => x.SortOrder)
            .ToListAsync(ct);

        foreach (var row in rows)
        {
            if (!result.TryGetValue(row.ReviewId.Value, out var list))
            {
                list = new List<ReviewMediaDto>();
                result[row.ReviewId.Value] = list;
            }

            list.Add(new ReviewMediaDto
            {
                MediaId = row.MediaId.Value,
                Url = urlResolver.ResolveMediaUrl(row.Media.Path.Value),
                SortOrder = row.SortOrder
            });
        }

        return result;
    }

    private async Task<Dictionary<Guid, string>?> LoadUserVotesAsync(
        IReadOnlyCollection<ProductReview> entities,
        UserId? currentUserId,
        CancellationToken ct)
    {
        if (currentUserId is null || entities.Count == 0)
            return null;

        var reviewIds = entities.Select(r => r.Id).ToList();

        var votes = await context.Set<Domain.Review.Entities.ReviewVote>()
            .AsNoTracking()
            .Where(v => reviewIds.Contains(v.ReviewId) && v.UserId == currentUserId)
            .Select(v => new { ReviewId = v.ReviewId.Value, Type = v.Type })
            .ToListAsync(ct);

        if (votes.Count == 0) return null;

        return votes.ToDictionary(v => v.ReviewId, v => v.Type.ToString());
    }

    private static ProductReviewDto MapToDto(
        ProductReview r,
        IReadOnlyDictionary<Guid, string>? votes,
        IReadOnlyDictionary<Guid, List<ReviewMediaDto>>? media = null)
    {
        string? userVote = null;
        if (votes is not null && votes.TryGetValue(r.Id.Value, out var voteValue))
            userVote = voteValue;

        return new ProductReviewDto
        {
            Id = r.Id.Value,
            ProductId = r.ProductId.Value,
            UserId = r.UserId.Value,
            UserFullName = r.User?.FullName?.ToString() ?? "کاربر مهمان",
            Rating = r.Rating.Value,
            Title = r.Title,
            Comment = r.Comment,
            AdminReply = r.AdminReply,
            Status = r.Status.Value,
            IsVerifiedPurchase = r.IsVerifiedPurchase,
            LikeCount = r.LikeCount,
            DislikeCount = r.DislikeCount,
            UserVote = userVote,
            CreatedAt = r.CreatedAt,
            Media = media is not null && media.TryGetValue(r.Id.Value, out var items)
                ? items
                : []
        };
    }
}
