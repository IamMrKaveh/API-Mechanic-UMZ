namespace Application.Risk.Features.Commands.UpdateRiskSettings;

public sealed class UpdateRiskSettingsValidator : AbstractValidator<UpdateRiskSettingsCommand>
{
    public UpdateRiskSettingsValidator()
    {
        RuleFor(x => x.HoldThreshold)
            .InclusiveBetween(0, 100)
            .WithName("آستانه نگهداری").WithMessage("آستانه نگهداری ریسک باید بین ۰ تا ۱۰۰ باشد.");

        RuleFor(x => x.MinimumLabelledOutcomes)
            .GreaterThanOrEqualTo(1)
            .WithName("حداقل تصمیم‌های برچسب‌دار")
            .WithMessage("حداقل تعداد تصمیم‌های برچسب‌دار برای آموزش مدل باید حداقل ۱ باشد.");

        RuleFor(x => x.RetentionDays)
            .GreaterThanOrEqualTo(1)
            .WithName("مدت نگهداری")
            .WithMessage("مدت نگهداری داده‌های ریسک باید حداقل ۱ روز باشد.");
    }
}
