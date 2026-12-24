using Application.Audit.Contracts;
using Application.Pricing.Features.Shared;
using Domain.Pricing.Interfaces;
using Domain.Pricing.ValueObjects;
using Domain.User.ValueObjects;
using Domain.Variant.Interfaces;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Pricing.Features.Commands.RejectPriceSuggestion;

public sealed record RejectPriceSuggestionCommand(Guid Id, string Reason) : ICommand<PriceSuggestionDto>;

public sealed class RejectPriceSuggestionHandler(
    IPriceSuggestionRepository repository,
    IVariantRepository variantRepository,
    IAuditService auditService,
    IUnitOfWork unitOfWork,
    ICurrentUserService currentUserService,
    IFeatureManager featureManager,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<RejectPriceSuggestionCommand, PriceSuggestionDto>
{
    public async Task<ServiceResult<PriceSuggestionDto>> Handle(
        RejectPriceSuggestionCommand request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.DynamicPricing))
            return ServiceResult<PriceSuggestionDto>.Failure("قابلیت قیمت‌گذاری پویا غیرفعال است.");

        var suggestion = await repository.GetByIdAsync(PriceSuggestionId.From(request.Id), ct);
        if (suggestion is null)
            return ServiceResult<PriceSuggestionDto>.NotFound("پیشنهاد قیمت یافت نشد.");

        if (suggestion.Status != Domain.Pricing.Enums.PriceSuggestionStatus.Pending)
            return ServiceResult<PriceSuggestionDto>.Failure("این پیشنهاد قبلاً بررسی شده است.", ErrorType.BusinessRule);

        var now = dateTimeProvider.UtcNow;
        try
        {
            suggestion.Reject(request.Reason, currentUserService.UserId, now);
        }
        catch (DomainException ex)
        {
            return ServiceResult<PriceSuggestionDto>.Failure(ex.Message, ErrorType.BusinessRule);
        }

        repository.Update(suggestion);
        await unitOfWork.SaveChangesAsync(ct);

        await auditService.LogAsync(
            "Pricing",
            "RejectPriceSuggestion",
            IpAddress.Unknown,
            currentUserService.UserId is null ? null : UserId.From(currentUserService.UserId.Value),
            entityType: "PriceSuggestion",
            entityId: suggestion.Id.Value.ToString(),
            details: $"variant={suggestion.VariantId.Value}; reason={suggestion.RejectionReason}",
            ct: ct);

        var variant = await variantRepository.GetByIdAsync(suggestion.VariantId, ct);

        return ServiceResult<PriceSuggestionDto>.Success(
            PricingMapper.ToDto(suggestion, variant?.Sku.Value ?? string.Empty, variant?.Product?.Name.Value ?? string.Empty));
    }
}
