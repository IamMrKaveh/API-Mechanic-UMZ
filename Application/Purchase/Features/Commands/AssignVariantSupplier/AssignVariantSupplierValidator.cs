namespace Application.Purchase.Features.Commands.AssignVariantSupplier;

public class AssignVariantSupplierValidator : AbstractValidator<AssignVariantSupplierCommand>
{
    public AssignVariantSupplierValidator()
    {
        RuleFor(x => x.VariantId)
            .NotEmpty().WithName("شناسه واریانت").WithMessage("شناسه واریانت الزامی است.");

        RuleFor(x => x.SupplierId)
            .NotEmpty().WithName("شناسه تأمین‌کننده").WithMessage("شناسه تأمین‌کننده الزامی است.");
    }
}
