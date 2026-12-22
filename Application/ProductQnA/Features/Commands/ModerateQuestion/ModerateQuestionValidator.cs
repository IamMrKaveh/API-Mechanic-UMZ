namespace Application.ProductQnA.Features.Commands.ModerateQuestion;

public sealed class ModerateQuestionValidator : AbstractValidator<ModerateQuestionCommand>
{
    public ModerateQuestionValidator()
    {
        RuleFor(x => x.QuestionId).NotEmpty().WithMessage("شناسه پرسش الزامی است.");
        RuleFor(x => x.Status)
            .NotEmpty().WithMessage("وضعیت پرسش الزامی است.")
            .Must(status => string.Equals(status, "Approved", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(status, "Rejected", StringComparison.OrdinalIgnoreCase))
            .WithMessage("وضعیت پرسش نامعتبر است.");
    }
}
