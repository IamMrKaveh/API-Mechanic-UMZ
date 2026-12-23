namespace Application.Tax.Features.Commands.SubmitInvoice;

public class SubmitInvoiceValidator : AbstractValidator<SubmitInvoiceCommand>
{
    public SubmitInvoiceValidator()
    {
        RuleFor(x => x.InvoiceId)
            .NotEmpty().WithName("شناسه فاکتور").WithMessage("شناسه فاکتور الزامی است.");
    }
}
