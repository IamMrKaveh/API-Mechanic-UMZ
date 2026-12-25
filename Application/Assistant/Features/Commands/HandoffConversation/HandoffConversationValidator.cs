namespace Application.Assistant.Features.Commands.HandoffConversation;

public sealed class HandoffConversationValidator : AbstractValidator<HandoffConversationCommand>
{
    public HandoffConversationValidator()
    {
        RuleFor(x => x.ConversationId)
            .NotEmpty().WithMessage("شناسه گفتگو الزامی است.");

        RuleFor(x => x.Consent)
            .Equal(true).WithMessage("برای ثبت تیکت، رضایت کاربر به انتقال گفتگو الزامی است.");

        RuleFor(x => x.Subject)
            .MaximumLength(150).WithMessage("موضوع تیکت حداکثر ۱۵۰ نویسه است.");
    }
}
