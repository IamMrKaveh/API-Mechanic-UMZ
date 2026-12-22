namespace Application.Experiment.Features.Commands.ChangeExperimentStatus;

public class ChangeExperimentStatusValidator : AbstractValidator<ChangeExperimentStatusCommand>
{
    private static readonly string[] AllowedActions = ["start", "pause", "complete"];

    public ChangeExperimentStatusValidator()
    {
        RuleFor(x => x.Id)
            .NotEmpty().WithName("شناسه آزمایش").WithMessage("شناسه آزمایش الزامی است.");

        RuleFor(x => x.Action)
            .NotEmpty().WithName("عملیات").WithMessage("عملیات الزامی است.")
            .Must(action => AllowedActions.Contains(action, StringComparer.OrdinalIgnoreCase))
            .WithName("عملیات").WithMessage("عملیات باید یکی از start، pause یا complete باشد.");
    }
}
