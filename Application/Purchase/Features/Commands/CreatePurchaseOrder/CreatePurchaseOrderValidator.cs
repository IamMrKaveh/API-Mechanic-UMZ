namespace Application.Purchase.Features.Commands.CreatePurchaseOrder;

public class CreatePurchaseOrderValidator : AbstractValidator<CreatePurchaseOrderCommand>
{
    public CreatePurchaseOrderValidator()
    {
        RuleFor(x => x.SupplierId)
            .NotEmpty().WithName("شناسه تأمین‌کننده").WithMessage("شناسه تأمین‌کننده الزامی است.");

        RuleFor(x => x.Note)
            .MaximumLength(500).WithName("توضیح").WithMessage("توضیح نمی‌تواند بیش از ۵۰۰ کاراکتر باشد.");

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
