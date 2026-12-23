using Application.Tax.Features.Commands;
using Application.Tax.Features.Shared;
using Domain.Tax.Aggregates;
using Domain.Tax.Interfaces;
using Domain.Tax.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Tax.Features.Commands.CreateTaxRate;

public sealed record CreateTaxRateCommand(
    Guid TaxCategoryId,
    decimal Percentage,
    DateTime EffectiveFrom,
    DateTime? EffectiveTo) : ICommand<TaxRateDto>;

public sealed class CreateTaxRateHandler(
    ITaxRepository taxRepository,
    IUnitOfWork unitOfWork,
    IFeatureManager featureManager,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<CreateTaxRateCommand, TaxRateDto>
{
    public async Task<ServiceResult<TaxRateDto>> Handle(CreateTaxRateCommand request, CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.TaxInvoice))
            return ServiceResult<TaxRateDto>.Failure("قابلیت مالیات و فاکتور رسمی غیرفعال است.");

        var category = await taxRepository.GetCategoryByIdAsync(
            TaxCategoryId.From(request.TaxCategoryId), ct);

        if (category is null)
            return ServiceResult<TaxRateDto>.NotFound("دسته‌بندی مالیاتی یافت نشد.");

        if (!category.IsActive)
            return ServiceResult<TaxRateDto>.Failure("دسته‌بندی مالیاتی غیرفعال است.");

        var overlapping = await taxRepository.ListRatesAsync(category.Id, ct);
        var conflict = overlapping.FirstOrDefault(existing =>
            existing.EffectiveFrom < (request.EffectiveTo ?? DateTime.MaxValue)
            && request.EffectiveFrom < (existing.EffectiveTo ?? DateTime.MaxValue));

        if (conflict is not null)
            return ServiceResult<TaxRateDto>.Conflict("بازه زمانی این نرخ با نرخ دیگری هم‌پوشانی دارد.");

        TaxRate rate;
        try
        {
            rate = TaxRate.Create(
                category.Id,
                request.Percentage,
                request.EffectiveFrom,
                request.EffectiveTo,
                dateTimeProvider.UtcNow);
        }
        catch (DomainException ex)
        {
            return ServiceResult<TaxRateDto>.Failure(ex.Message, ErrorType.BusinessRule);
        }

        await taxRepository.AddRateAsync(rate, ct);
        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<TaxRateDto>.Success(TaxMapper.ToDto(rate));
    }
}
