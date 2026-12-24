
namespace Application.Purchase.Features.Commands.UpdatePurchaseOrderLines;

public class UpdatePurchaseOrderLinesValidator : AbstractValidator<UpdatePurchaseOrderLinesCommand>
{
    public UpdatePurchaseOrderLinesValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty().WithName("شناسه سفارش").WithMessage("شناسه سفارش خرید الزامی است.");

        RuleFor(x => x.Lines)
            .NotEmpty().WithName("ردیف‌ها").WithMessage("سفارش خرید باید حداقل یک ردیف داشته باشد.");

        RuleForEach(x => x.Lines).ChildRules(line =>
        {
            line.RuleFor(l => l.VariantId)
                .NotEmpty().WithName("شناسه واریانت").WithMessage("شناسه واریانت الزامی است.");

            line.RuleFor(l => l.Quantity)
                .GreaterThan(0).WithName("تعداد").WithMessage("تعداد باید بزرگ‌تر از صفر باشد.");
        });
    }
}
