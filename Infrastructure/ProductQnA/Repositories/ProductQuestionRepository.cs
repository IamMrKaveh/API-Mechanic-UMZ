using Domain.ProductQnA.Aggregates;
using Domain.ProductQnA.Interfaces;
using Domain.ProductQnA.ValueObjects;
using Domain.User.ValueObjects;
using Infrastructure.Persistence.Repositories;

namespace Infrastructure.ProductQnA.Repositories;

public sealed class ProductQuestionRepository(DBContext context)
    : RepositoryBase<ProductQuestion, QuestionId>(context), IProductQuestionRepository
{
    public async Task<ProductQuestion?> GetByIdWithAnswersAsync(
        QuestionId id,
        CancellationToken ct = default)
        => await Context.ProductQuestions
            .Include(q => q.Answers)
            .FirstOrDefaultAsync(q => q.Id == id, ct);

    public Task<int> CountPendingByUserSinceAsync(
        UserId userId,
        DateTime since,
        CancellationToken ct = default)
        => Context.ProductQuestions
            .CountAsync(q =>
                q.UserId == userId &&
                q.Status == QuestionStatus.Pending &&
                q.CreatedAt >= since, ct);
}
