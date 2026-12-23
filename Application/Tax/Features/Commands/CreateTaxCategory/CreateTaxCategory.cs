using Application.Tax.Features.Commands;
using Application.Tax.Features.Shared;
using Domain.Tax.Aggregates;
using Domain.Tax.Interfaces;
using Domain.Tax.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Tax.Features.Commands.CreateTaxCategory;

public sealed record CreateTaxCategoryCommand(
    string Name,
    string? Description,
    bool IsDefault) : ICommand<TaxCategoryDto>;

public sealed class CreateTaxCategoryHandler(
    ITaxRepository taxRepository,
    IUnitOfWork unitOfWork,
    IFeatureManager featureManager,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<CreateTaxCategoryCommand, TaxCategoryDto>
{
    public async Task<ServiceResult<TaxCategoryDto>> Handle(
        CreateTaxCategoryCommand request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.TaxInvoice))
            return ServiceResult<TaxCategoryDto>.Failure("قابلیت مالیات و فاکتور رسمی غیرفعال است.");

        var existing = await taxRepository.ListCategoriesAsync(ct);
        if (existing.Any(c => string.Equals(c.Name, request.Name.Trim(), StringComparison.OrdinalIgnoreCase)))
            return ServiceResult<TaxCategoryDto>.Conflict("دسته‌بندی مالیاتی با این نام وجود دارد.");

        if (request.IsDefault)
            foreach (var category in existing.Where(c => c.IsDefault))
            {
                category.ClearDefault(dateTimeProvider.UtcNow);
                taxRepository.UpdateCategory(category);
            }

        var created = TaxCategory.Create(
            request.Name,
            request.Description,
            request.IsDefault,
            dateTimeProvider.UtcNow);

        await taxRepository.AddCategoryAsync(created, ct);
        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<TaxCategoryDto>.Success(TaxMapper.ToDto(created, null));
    }
}
