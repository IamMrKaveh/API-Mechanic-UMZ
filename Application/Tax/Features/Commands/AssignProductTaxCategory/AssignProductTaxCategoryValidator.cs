namespace Application.Tax.Features.Commands.AssignProductTaxCategory;

public class AssignProductTaxCategoryValidator : AbstractValidator<AssignProductTaxCategoryCommand>
{
    public AssignProductTaxCategoryValidator()
    {
        RuleFor(x => x.ProductId)
            .NotEmpty().WithName("شناسه محصول").WithMessage("شناسه محصول الزامی است.");
    }
}
