using Application.Product.Features.Shared;

namespace Application.Product.Features.Queries.GetProductSlugs;

public sealed record GetProductSlugsQuery(int Page = 1, int PageSize = 100)
    : IQuery<PaginatedResult<ProductSlugDto>>;

public sealed class GetProductSlugsHandler(IProductQueryService productQueryService)
    : IQueryHandler<GetProductSlugsQuery, PaginatedResult<ProductSlugDto>>
{
    public async Task<ServiceResult<PaginatedResult<ProductSlugDto>>> Handle(
        GetProductSlugsQuery request, CancellationToken ct)
    {
        var result = await productQueryService.GetPublicProductSlugsAsync(
            request.Page, request.PageSize, ct);
        return ServiceResult<PaginatedResult<ProductSlugDto>>.Success(result);
    }
}
