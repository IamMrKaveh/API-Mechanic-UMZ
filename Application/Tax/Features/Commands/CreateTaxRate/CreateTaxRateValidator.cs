namespace Application.Tax.Features.Commands.CreateTaxRate;

public class CreateTaxRateValidator : AbstractValidator<CreateTaxRateCommand>
{
    public CreateTaxRateValidator()
    {
        RuleFor(x => x.TaxCategoryId)
            .NotEmpty().WithName("شناسه دسته‌بندی مالیاتی").WithMessage("شناسه دسته‌بندی مالیاتی الزامی است.");

        RuleFor(x => x.Percentage)
            .GreaterThanOrEqualTo(0).WithName("درصد مالیات").WithMessage("درصد مالیات نمی‌تواند منفی باشد.")
            .LessThanOrEqualTo(100).WithName("درصد مالیات").WithMessage("درصد مالیات نمی‌تواند بیش از ۱۰۰ باشد.");

        RuleFor(x => x.EffectiveFrom)
            .NotEmpty().WithName("تاریخ شروع اثر").WithMessage("تاریخ شروع اثر الزامی است.");

        RuleFor(x => x.EffectiveTo)
            .GreaterThan(x => x.EffectiveFrom)
            .When(x => x.EffectiveTo.HasValue)
            .WithName("تاریخ پایان اثر").WithMessage("تاریخ پایان اثر باید بعد از تاریخ شروع اثر باشد.");
    }
}
