using Application.Pricing.Contracts;
using Application.Pricing.Features.Shared;
using Application.Pricing.Options;
using Domain.Pricing.Aggregates;
using Domain.Pricing.Interfaces;
using Domain.Pricing.Services;
using Domain.Variant.ValueObjects;
using Microsoft.Extensions.Options;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Pricing.Features.Commands.RefreshPriceSuggestions;

public sealed record RefreshPriceSuggestionsCommand : ICommand<int>;

public sealed class RefreshPriceSuggestionsHandler(
    IPriceSignalReader signalReader,
    IPriceSuggestionRepository repository,
    IUnitOfWork unitOfWork,
    IFeatureManager featureManager,
    IDateTimeProvider dateTimeProvider,
    IOptions<DynamicPricingOptions> options)
    : ICommandHandler<RefreshPriceSuggestionsCommand, int>
{
    private readonly DynamicPricingOptions _options = options.Value;

    public async Task<ServiceResult<int>> Handle(RefreshPriceSuggestionsCommand request, CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.DynamicPricing))
            return ServiceResult<int>.Failure("قابلیت قیمت‌گذاری پویا غیرفعال است.");

        var now = dateTimeProvider.UtcNow;
        var signals = await signalReader.ReadSignalsAsync(_options.SuggestionLimit, ct);
        var created = 0;

        foreach (var signal in signals)
        {
            var variantId = VariantId.From(signal.VariantId);

            if (await repository.HasPendingForVariantAsync(variantId, ct))
                continue;

            var advice = PriceAdvisor.Suggest(
                new PriceSignalInput(
                    signal.CurrentPrice,
                    signal.AverageDailySales,
                    signal.AvailableStock,
                    signal.UnitCost,
                    signal.LastAcceptedChangeAt),
                new PriceGuardrailOptions(
                    _options.MaxChangePercentage,
                    _options.MinMarginPercentage,
                    _options.CooldownDays,
                    _options.TargetStockCoverDays,
                    _options.StepPercentage),
                now);

            if (advice is null)
                continue;

            var suggestion = PriceSuggestion.Create(
                variantId,
                signal.CurrentPrice,
                advice.SuggestedPrice,
                advice.Explanation,
                signal.AverageDailySales,
                advice.StockCoverDays,
                _options.SalesWindowDays,
                signal.UnitCost,
                now);

            await repository.AddAsync(suggestion, ct);
            created++;
        }

        if (created > 0)
            await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<int>.Success(created);
    }
}
