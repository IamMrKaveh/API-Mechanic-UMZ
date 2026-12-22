using Domain.Common.Interfaces;
using Domain.Product.ValueObjects;
using Domain.ProductQnA.Aggregates;
using Domain.ProductQnA.ValueObjects;
using Domain.User.ValueObjects;

namespace Domain.ProductQnA.Interfaces;

public interface IProductQuestionRepository : IRepository<ProductQuestion, QuestionId>
{
    Task<ProductQuestion?> GetByIdWithAnswersAsync(QuestionId id, CancellationToken ct = default);

    Task<int> CountPendingByUserSinceAsync(UserId userId, DateTime since, CancellationToken ct = default);
}
