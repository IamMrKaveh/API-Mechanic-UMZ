namespace Application.Experiment.Features.Commands.CreateExperiment;

public class CreateExperimentValidator : AbstractValidator<CreateExperimentCommand>
{
    public CreateExperimentValidator()
    {
        RuleFor(x => x.Key)
            .NotEmpty().WithName("کلید آزمایش").WithMessage("کلید آزمایش الزامی است.")
            .MaximumLength(64).WithName("کلید آزمایش").WithMessage("کلید آزمایش نمی‌تواند بیش از ۶۴ کاراکتر باشد.");

        RuleFor(x => x.Name)
            .NotEmpty().WithName("نام آزمایش").WithMessage("نام آزمایش الزامی است.")
            .MaximumLength(120).WithName("نام آزمایش").WithMessage("نام آزمایش نمی‌تواند بیش از ۱۲۰ کاراکتر باشد.");

        RuleFor(x => x.Description)
            .MaximumLength(500).WithName("توضیح").WithMessage("توضیح نمی‌تواند بیش از ۵۰۰ کاراکتر باشد.");

        RuleFor(x => x.PrimaryMetric)
            .NotEmpty().WithName("معیار اصلی").WithMessage("معیار اصلی الزامی است.")
            .MaximumLength(64).WithName("معیار اصلی").WithMessage("معیار اصلی نمی‌تواند بیش از ۶۴ کاراکتر باشد.");

        RuleFor(x => x.TrafficAllocation)
            .InclusiveBetween(1, 100).WithName("سهم ترافیک").WithMessage("سهم ترافیک باید بین ۱ تا ۱۰۰ باشد.");

        RuleFor(x => x.Variants)
            .NotEmpty().WithName("واریانت‌ها").WithMessage("حداقل دو واریانت الزامی است.")
            .Must(variants => variants.Count >= 2)
            .WithName("واریانت‌ها").WithMessage("حداقل دو واریانت الزامی است.")
            .Must(variants => variants.Sum(v => v.Weight) == 100)
            .WithName("واریانت‌ها").WithMessage("مجموع وزن واریانت‌ها باید دقیقاً ۱۰۰ باشد.");

        RuleForEach(x => x.Variants).ChildRules(variant =>
        {
            variant.RuleFor(v => v.Key)
                .NotEmpty().WithName("کلید واریانت").WithMessage("کلید واریانت الزامی است.")
                .MaximumLength(32).WithName("کلید واریانت").WithMessage("کلید واریانت نمی‌تواند بیش از ۳۲ کاراکتر باشد.");

            variant.RuleFor(v => v.Weight)
                .InclusiveBetween(1, 100).WithName("وزن واریانت").WithMessage("وزن واریانت باید بین ۱ تا ۱۰۰ باشد.");
        });

        RuleFor(x => x)
            .Must(x => x.StartAt is null || x.EndAt is null || x.EndAt > x.StartAt)
            .WithName("تاریخ پایان").WithMessage("تاریخ پایان باید بعد از تاریخ شروع باشد.");
    }
}
