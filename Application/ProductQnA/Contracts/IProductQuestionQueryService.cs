using Application.ProductQnA.Features.Shared;
using Domain.Product.ValueObjects;
using Domain.ProductQnA.ValueObjects;

namespace Application.ProductQnA.Contracts;

public interface IProductQuestionQueryService
{
    Task<PaginatedResult<ProductQuestionDto>> GetApprovedForProductAsync(
        ProductId productId,
        int page,
        int pageSize,
        CancellationToken ct = default);

    Task<PaginatedResult<ProductQuestionDto>> GetAdminListAsync(
        string status,
        int page,
        int pageSize,
        CancellationToken ct = default);

    Task<ProductQuestionDto?> GetByIdAsync(
        QuestionId id,
        CancellationToken ct = default);
}
