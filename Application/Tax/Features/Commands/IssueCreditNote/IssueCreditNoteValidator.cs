namespace Application.Tax.Features.Commands.IssueCreditNote;

public class IssueCreditNoteValidator : AbstractValidator<IssueCreditNoteCommand>
{
    public IssueCreditNoteValidator()
    {
        RuleFor(x => x.OrderId)
            .NotEmpty().WithName("شناسه سفارش").WithMessage("شناسه سفارش الزامی است.");

        RuleFor(x => x.Reason)
            .NotEmpty().WithName("علت").WithMessage("علت صدور صورتحساب اصلاحی الزامی است.")
            .MaximumLength(500).WithName("علت").WithMessage("علت نمی‌تواند بیش از ۵۰۰ کاراکتر باشد.");
    }
}
