namespace Application.Assistant.Features.Commands.StartAssistantChat;

public sealed class StartAssistantChatValidator : AbstractValidator<StartAssistantChatCommand>
{
    public StartAssistantChatValidator()
    {
        RuleFor(x => x.Message)
            .NotEmpty().WithMessage("متن پیام الزامی است.")
            .MaximumLength(2000).WithMessage("متن پیام حداکثر ۲۰۰۰ نویسه است.");
    }
}
