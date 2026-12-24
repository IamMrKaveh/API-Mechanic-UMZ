namespace Application.Pricing.Features.Commands.RejectPriceSuggestion;

public class RejectPriceSuggestionValidator : AbstractValidator<RejectPriceSuggestionCommand>
{
    public RejectPriceSuggestionValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty().WithName("شناسه پیشنهاد").WithMessage("شناسه پیشنهاد قیمت الزامی است.");

        RuleFor(x => x.Reason)
            .NotEmpty().WithName("علت رد").WithMessage("علت رد پیشنهاد قیمت الزامی است.")
            .MaximumLength(500).WithName("علت رد").WithMessage("علت رد نمی‌تواند بیش از ۵۰۰ کاراکتر باشد.");
    }
}
