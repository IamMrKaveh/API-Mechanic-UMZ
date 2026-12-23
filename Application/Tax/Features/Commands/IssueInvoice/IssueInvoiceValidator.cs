namespace Application.Tax.Features.Commands.IssueInvoice;

public class IssueInvoiceValidator : AbstractValidator<IssueInvoiceCommand>
{
    public IssueInvoiceValidator()
    {
        RuleFor(x => x.OrderId)
            .NotEmpty().WithName("شناسه سفارش").WithMessage("شناسه سفارش الزامی است.");
    }
}
