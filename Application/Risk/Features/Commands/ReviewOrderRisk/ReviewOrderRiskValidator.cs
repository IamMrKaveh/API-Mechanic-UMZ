namespace Application.Risk.Features.Commands.ReviewOrderRisk;

public sealed class ReviewOrderRiskValidator : AbstractValidator<ReviewOrderRiskCommand>
{
    public ReviewOrderRiskValidator()
    {
        RuleFor(x => x.AssessmentId)
            .NotEmpty().WithName("شناسه ارزیابی").WithMessage("شناسه ارزیابی ریسک الزامی است.");

        RuleFor(x => x.Reason)
            .MaximumLength(500).WithName("دلیل").WithMessage("دلیل تصمیم حداکثر ۵۰۰ نویسه است.");

        RuleFor(x => x.Reason)
            .NotEmpty().When(x => !x.Approve)
            .WithName("دلیل").WithMessage("دلیل رد سفارش مشکوک الزامی است.");
    }
}
