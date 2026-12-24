namespace Application.Pricing.Features.Commands.AcceptPriceSuggestion;

public class AcceptPriceSuggestionValidator : AbstractValidator<AcceptPriceSuggestionCommand>
{
    public AcceptPriceSuggestionValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty().WithName("شناسه پیشنهاد").WithMessage("شناسه پیشنهاد قیمت الزامی است.");
    }
}
