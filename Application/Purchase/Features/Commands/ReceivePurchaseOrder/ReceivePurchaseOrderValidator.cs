namespace Application.Purchase.Features.Commands.ReceivePurchaseOrder;

public class ReceivePurchaseOrderValidator : AbstractValidator<ReceivePurchaseOrderCommand>
{
    public ReceivePurchaseOrderValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty().WithName("شناسه سفارش").WithMessage("شناسه سفارش خرید الزامی است.");
    }
}
