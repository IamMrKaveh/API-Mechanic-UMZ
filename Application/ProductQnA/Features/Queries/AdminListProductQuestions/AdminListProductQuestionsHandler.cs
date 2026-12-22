using Application.ProductQnA.Contracts;
using Application.ProductQnA.Features.Shared;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.ProductQnA.Features.Queries.AdminListProductQuestions;

public sealed record AdminListProductQuestionsQuery(
    string Status = "Pending",
    int Page = 1,
    int PageSize = 10)
    : IQuery<PaginatedResult<ProductQuestionDto>>;

public sealed class AdminListProductQuestionsHandler(
    IProductQuestionQueryService queryService,
    IFeatureManager featureManager)
    : IQueryHandler<AdminListProductQuestionsQuery, PaginatedResult<ProductQuestionDto>>
{
    public async Task<ServiceResult<PaginatedResult<ProductQuestionDto>>> Handle(
        AdminListProductQuestionsQuery request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.ProductQnA))
            return ServiceResult<PaginatedResult<ProductQuestionDto>>.Failure(
                "پرسش و پاسخ محصول غیرفعال است.");

        var result = await queryService.GetAdminListAsync(
            request.Status, request.Page, request.PageSize, ct);

        return ServiceResult<PaginatedResult<ProductQuestionDto>>.Success(result);
    }
}
