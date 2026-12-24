namespace Application.Risk.Features.Commands.PromoteRiskModel;

public sealed class PromoteRiskModelValidator : AbstractValidator<PromoteRiskModelCommand>
{
    public PromoteRiskModelValidator()
    {
        RuleFor(x => x.ModelId)
            .NotEmpty().WithName("شناسه مدل").WithMessage("شناسه مدل ریسک الزامی است.");
    }
}
