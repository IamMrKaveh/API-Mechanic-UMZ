namespace Application.Campaign.Features.Commands.ChangeCampaignStatus;

public class ChangeCampaignStatusValidator : AbstractValidator<ChangeCampaignStatusCommand>
{
    private static readonly string[] AllowedActions = ["start", "end", "cancel"];

    public ChangeCampaignStatusValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty().WithName("شناسه کمپین").WithMessage("شناسه کمپین الزامی است.");

        RuleFor(x => x.Action)
            .NotEmpty().WithName("عملیات").WithMessage("عملیات الزامی است.")
            .Must(action => AllowedActions.Contains(action, StringComparer.OrdinalIgnoreCase))
            .WithName("عملیات").WithMessage("عملیات باید یکی از start، end یا cancel باشد.");
    }
}
