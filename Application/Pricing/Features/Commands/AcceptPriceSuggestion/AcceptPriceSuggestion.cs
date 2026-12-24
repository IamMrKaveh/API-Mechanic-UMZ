using Application.Audit.Contracts;
using Application.Pricing.Features.Shared;
using Application.Pricing.Options;
using Domain.Campaign.Enums;
using Domain.Campaign.Interfaces;
using Domain.Pricing.Interfaces;
using Domain.Pricing.Services;
using Domain.Pricing.ValueObjects;
using Domain.Variant.Interfaces;
using Domain.Variant.ValueObjects;
using CampaignEntity = Domain.Campaign.Aggregates.Campaign;
using Microsoft.Extensions.Options;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Pricing.Features.Commands.AcceptPriceSuggestion;

public sealed record AcceptPriceSuggestionCommand(Guid Id) : ICommand<PriceSuggestionDto>;

public sealed class AcceptPriceSuggestionHandler(
    IPriceSuggestionRepository repository,
    ICampaignRepository campaignRepository,
    IVariantRepository variantRepository,
    IAuditService auditService,
    IUnitOfWork unitOfWork,
    ICurrentUserService currentUserService,
    IFeatureManager featureManager,
    IDateTimeProvider dateTimeProvider,
    IOptions<DynamicPricingOptions> options)
    : ICommandHandler<AcceptPriceSuggestionCommand, PriceSuggestionDto>
{
    private readonly DynamicPricingOptions _options = options.Value;

    public async Task<ServiceResult<PriceSuggestionDto>> Handle(
        AcceptPriceSuggestionCommand request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.DynamicPricing))
            return ServiceResult<PriceSuggestionDto>.Failure("قابلیت قیمت‌گذاری پویا غیرفعال است.");

        var suggestion = await repository.GetByIdAsync(PriceSuggestionId.From(request.Id), ct);
        if (suggestion is null)
            return ServiceResult<PriceSuggestionDto>.NotFound("پیشنهاد قیمت یافت نشد.");

        if (suggestion.Status != Domain.Pricing.Enums.PriceSuggestionStatus.Pending)
            return ServiceResult<PriceSuggestionDto>.Failure("این پیشنهاد قبلاً بررسی شده است.", ErrorType.BusinessRule);

        var variant = await variantRepository.GetByIdAsync(suggestion.VariantId, ct);
        if (variant is null)
            return ServiceResult<PriceSuggestionDto>.NotFound("واریانت یافت نشد.");

        var now = dateTimeProvider.UtcNow;
        var currentPrice = variant.SellingPrice.Amount;
        var guardrails = new PriceGuardrailOptions(
            _options.MaxChangePercentage,
            _options.MinMarginPercentage,
            _options.CooldownDays,
            _options.TargetStockCoverDays,
            _options.StepPercentage);

        var changeViolation = PriceAdvisor.ValidateChange(
            currentPrice,
            suggestion.SuggestedPrice,
            suggestion.UnitCost,
            guardrails);
        if (changeViolation is not null)
            return ServiceResult<PriceSuggestionDto>.Failure(changeViolation, ErrorType.BusinessRule);

        var lastAccepted = await repository.GetLastAcceptedAtAsync(suggestion.VariantId, ct);
        var cooldownViolation = PriceAdvisor.ValidateCooldown(lastAccepted, _options.CooldownDays, now);
        if (cooldownViolation is not null)
            return ServiceResult<PriceSuggestionDto>.Failure(cooldownViolation, ErrorType.BusinessRule);

        CampaignEntity campaign;
        try
        {
            campaign = CampaignEntity.Create(
                $"کاهش قیمت {variant.Sku.Value}",
                "کمپین حاصل از پیشنهاد قیمت پویا",
                now,
                now.AddDays(_options.CampaignDurationDays <= 0 ? 14 : _options.CampaignDurationDays),
                priority: 5,
                CampaignDiscountType.FixedPrice,
                suggestion.SuggestedPrice,
                perUserLimit: null,
                allowDiscountCodes: false,
                targets: [(CampaignTargetType.Variant, suggestion.VariantId.Value)],
                quotas: [],
                now);
        }
        catch (DomainException ex)
        {
            return ServiceResult<PriceSuggestionDto>.Failure(ex.Message, ErrorType.BusinessRule);
        }

        await campaignRepository.AddAsync(campaign, ct);

        suggestion.Accept(campaign.Id.Value, currentUserService.UserId, now);
        repository.Update(suggestion);
        await unitOfWork.SaveChangesAsync(ct);

        await auditService.LogAsync(
            "Pricing",
            "AcceptPriceSuggestion",
            IpAddress.Unknown,
            currentUserService.UserId is null ? null : Domain.User.ValueObjects.UserId.From(currentUserService.UserId.Value),
            entityType: "PriceSuggestion",
            entityId: suggestion.Id.Value.ToString(),
            details: $"variant={variant.Id.Value}; from={currentPrice}; to={suggestion.SuggestedPrice}; campaign={campaign.Id.Value}",
            ct: ct);

        return ServiceResult<PriceSuggestionDto>.Success(
            PricingMapper.ToDto(suggestion, variant.Sku.Value, variant.Product?.Name.Value ?? string.Empty));
    }
}
