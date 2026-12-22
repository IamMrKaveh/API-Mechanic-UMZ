using Application.ProductQnA.Contracts;
using Application.ProductQnA.Features.Shared;
using Domain.Product.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.ProductQnA.Features.Queries.ListProductQuestions;

public sealed record ListProductQuestionsQuery(Guid ProductId, int Page = 1, int PageSize = 10)
    : IQuery<PaginatedResult<ProductQuestionDto>>;

public sealed class ListProductQuestionsHandler(
    IProductQuestionQueryService queryService,
    IFeatureManager featureManager)
    : IQueryHandler<ListProductQuestionsQuery, PaginatedResult<ProductQuestionDto>>
{
    public async Task<ServiceResult<PaginatedResult<ProductQuestionDto>>> Handle(
        ListProductQuestionsQuery request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.ProductQnA))
            return ServiceResult<PaginatedResult<ProductQuestionDto>>.Failure(
                "پرسش و پاسخ محصول غیرفعال است.");

        var result = await queryService.GetApprovedForProductAsync(
            ProductId.From(request.ProductId), request.Page, request.PageSize, ct);

        return ServiceResult<PaginatedResult<ProductQuestionDto>>.Success(result);
    }
}
