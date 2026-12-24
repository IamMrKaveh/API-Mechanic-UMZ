using Application.Purchase.Contracts;
using Application.Purchase.Features.Shared;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Purchase.Features.Queries.GetPurchaseSuggestions;

public sealed record GetPurchaseSuggestionsQuery : IQuery<IReadOnlyList<PurchaseSuggestionDto>>;

public sealed class GetPurchaseSuggestionsHandler(
    IPurchaseQueryService queryService,
    IFeatureManager featureManager)
    : IQueryHandler<GetPurchaseSuggestionsQuery, IReadOnlyList<PurchaseSuggestionDto>>
{
    public async Task<ServiceResult<IReadOnlyList<PurchaseSuggestionDto>>> Handle(
        GetPurchaseSuggestionsQuery request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.PurchasePlanning))
            return ServiceResult<IReadOnlyList<PurchaseSuggestionDto>>.Failure("قابلیت برنامه‌ریزی خرید غیرفعال است.");

        return ServiceResult<IReadOnlyList<PurchaseSuggestionDto>>.Success(
            await queryService.GetSuggestionsAsync(ct));
    }
}
