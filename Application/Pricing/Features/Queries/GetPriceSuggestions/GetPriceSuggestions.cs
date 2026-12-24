using Application.Pricing.Contracts;
using Application.Pricing.Features.Shared;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Pricing.Features.Queries.GetPriceSuggestions;

public sealed record GetPriceSuggestionsQuery : IQuery<IReadOnlyList<PriceSuggestionDto>>;

public sealed class GetPriceSuggestionsHandler(
    IPricingQueryService queryService,
    IFeatureManager featureManager)
    : IQueryHandler<GetPriceSuggestionsQuery, IReadOnlyList<PriceSuggestionDto>>
{
    public async Task<ServiceResult<IReadOnlyList<PriceSuggestionDto>>> Handle(
        GetPriceSuggestionsQuery request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.DynamicPricing))
            return ServiceResult<IReadOnlyList<PriceSuggestionDto>>.Failure("قابلیت قیمت‌گذاری پویا غیرفعال است.");

        return ServiceResult<IReadOnlyList<PriceSuggestionDto>>.Success(
            await queryService.GetSuggestionsAsync(ct));
    }
}
