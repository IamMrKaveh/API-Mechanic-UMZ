namespace Application.ProductQnA.Features.Commands.ModerateAnswer;

public sealed class ModerateAnswerValidator : AbstractValidator<ModerateAnswerCommand>
{
    public ModerateAnswerValidator()
    {
        RuleFor(x => x.QuestionId).NotEmpty().WithMessage("شناسه پرسش الزامی است.");
        RuleFor(x => x.AnswerId).NotEmpty().WithMessage("شناسه پاسخ الزامی است.");
        RuleFor(x => x.Status)
            .NotEmpty().WithMessage("وضعیت پاسخ الزامی است.")
            .Must(status => string.Equals(status, "Approved", StringComparison.OrdinalIgnoreCase)
                            || string.Equals(status, "Rejected", StringComparison.OrdinalIgnoreCase))
            .WithMessage("وضعیت پاسخ نامعتبر است.");
    }
}
