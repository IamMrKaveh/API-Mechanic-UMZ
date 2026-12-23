using Domain.Product.Interfaces;
using Domain.Product.ValueObjects;
using Domain.Tax.Interfaces;
using Domain.Tax.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Tax.Features.Commands.AssignProductTaxCategory;

public sealed record AssignProductTaxCategoryCommand(
    Guid ProductId,
    Guid? TaxCategoryId) : ICommand;

public sealed class AssignProductTaxCategoryHandler(
    IProductRepository productRepository,
    ITaxRepository taxRepository,
    IUnitOfWork unitOfWork,
    IFeatureManager featureManager)
    : ICommandHandler<AssignProductTaxCategoryCommand>
{
    public async Task<ServiceResult> Handle(AssignProductTaxCategoryCommand request, CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.TaxInvoice))
            return ServiceResult.Failure("قابلیت مالیات و فاکتور رسمی غیرفعال است.");

        var product = await productRepository.GetByIdAsync(ProductId.From(request.ProductId), ct);
        if (product is null)
            return ServiceResult.NotFound("محصول یافت نشد.");

        TaxCategoryId? taxCategoryId = null;
        if (request.TaxCategoryId.HasValue)
        {
            var categoryId = TaxCategoryId.From(request.TaxCategoryId.Value);
            var category = await taxRepository.GetCategoryByIdAsync(categoryId, ct);
            if (category is null)
                return ServiceResult.NotFound("دسته‌بندی مالیاتی یافت نشد.");

            taxCategoryId = categoryId;
        }

        product.ChangeTaxCategory(taxCategoryId);
        productRepository.Update(product);
        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult.Success();
    }
}
