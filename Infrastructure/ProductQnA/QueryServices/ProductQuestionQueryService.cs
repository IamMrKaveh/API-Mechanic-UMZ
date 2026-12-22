using Application.ProductQnA.Contracts;
using Application.ProductQnA.Features.Shared;
using Domain.Product.ValueObjects;
using Domain.ProductQnA.Aggregates;
using Domain.ProductQnA.ValueObjects;

namespace Infrastructure.ProductQnA.QueryServices;

public sealed class ProductQuestionQueryService(DBContext context) : IProductQuestionQueryService
{
    public async Task<PaginatedResult<ProductQuestionDto>> GetApprovedForProductAsync(
        ProductId productId,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var safePage = page <= 0 ? 1 : page;
        var safeSize = pageSize <= 0 ? 10 : pageSize;

        var query = context.ProductQuestions
            .AsNoTracking()
            .Include(q => q.Answers)
            .Where(q => q.ProductId == productId && q.Status == QuestionStatus.Approved);

        var total = await query.CountAsync(ct);
        var entities = await query
            .OrderByDescending(q => q.CreatedAt)
            .Skip((safePage - 1) * safeSize)
            .Take(safeSize)
            .ToListAsync(ct);

        var items = await MapQuestionsAsync(entities, approvedAnswersOnly: true, ct);
        return new PaginatedResult<ProductQuestionDto>(items, total, safePage, safeSize);
    }

    public async Task<PaginatedResult<ProductQuestionDto>> GetAdminListAsync(
        string status,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var safePage = page <= 0 ? 1 : page;
        var safeSize = pageSize <= 0 ? 10 : pageSize;

        var query = context.ProductQuestions
            .AsNoTracking()
            .Include(q => q.Answers)
            .AsQueryable();

        if (!string.Equals(status, "All", StringComparison.OrdinalIgnoreCase))
        {
            var statusValue = QuestionStatus.From(status);
            query = query.Where(q => q.Status == statusValue);
        }

        var total = await query.CountAsync(ct);
        var entities = await query
            .OrderByDescending(q => q.CreatedAt)
            .Skip((safePage - 1) * safeSize)
            .Take(safeSize)
            .ToListAsync(ct);

        var items = await MapQuestionsAsync(entities, approvedAnswersOnly: false, ct);
        return new PaginatedResult<ProductQuestionDto>(items, total, safePage, safeSize);
    }

    public async Task<ProductQuestionDto?> GetByIdAsync(QuestionId id, CancellationToken ct = default)
    {
        var entity = await context.ProductQuestions
            .AsNoTracking()
            .Include(q => q.Answers)
            .FirstOrDefaultAsync(q => q.Id == id, ct);

        if (entity is null) return null;

        var items = await MapQuestionsAsync([entity], approvedAnswersOnly: false, ct);
        return items[0];
    }

    private async Task<List<ProductQuestionDto>> MapQuestionsAsync(
        IReadOnlyCollection<ProductQuestion> questions,
        bool approvedAnswersOnly,
        CancellationToken ct)
    {
        if (questions.Count == 0) return [];

        var userIds = questions.Select(q => q.UserId).Distinct().ToList();
        var users = await context.Users
            .AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .Select(u => new { u.Id, u.FullName.FirstName, u.FullName.LastName })
            .ToListAsync(ct);
        var names = users.ToDictionary(
            u => u.Id.Value,
            u => $"{u.FirstName} {u.LastName}".Trim());

        return questions
            .Select(q => ProductQuestionMapper.ToDto(
                q,
                names.GetValueOrDefault(q.UserId.Value),
                approvedAnswersOnly))
            .ToList();
    }
}
