namespace Application.Purchase.Features.Commands.CancelPurchaseOrder;

public class CancelPurchaseOrderValidator : AbstractValidator<CancelPurchaseOrderCommand>
{
    public CancelPurchaseOrderValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty().WithName("شناسه سفارش").WithMessage("شناسه سفارش خرید الزامی است.");
    }
}
