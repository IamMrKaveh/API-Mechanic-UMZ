namespace Application.Campaign.Features.Commands.CreateCampaign;

public class CreateCampaignValidator : AbstractValidator<CreateCampaignCommand>
{
    public CreateCampaignValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithName("نام کمپین").WithMessage("نام کمپین الزامی است.")
            .MaximumLength(120).WithName("نام کمپین").WithMessage("نام کمپین نمی‌تواند بیش از ۱۲۰ کاراکتر باشد.");

        RuleFor(x => x.Description)
            .MaximumLength(500).WithName("توضیح").WithMessage("توضیح نمی‌تواند بیش از ۵۰۰ کاراکتر باشد.");

        RuleFor(x => x.StartAt)
            .NotEmpty().WithName("تاریخ شروع").WithMessage("تاریخ شروع الزامی است.");

        RuleFor(x => x.EndAt)
            .NotEmpty().WithName("تاریخ پایان").WithMessage("تاریخ پایان الزامی است.")
            .GreaterThan(x => x.StartAt).WithName("تاریخ پایان").WithMessage("تاریخ پایان باید بعد از تاریخ شروع باشد.");

        RuleFor(x => x.DiscountType)
            .NotEmpty().WithName("نوع تخفیف").WithMessage("نوع تخفیف الزامی است.")
            .Must(type => type is "Percentage" or "FixedPrice")
            .WithName("نوع تخفیف").WithMessage("نوع تخفیف باید Percentage یا FixedPrice باشد.");

        RuleFor(x => x.DiscountValue)
            .GreaterThan(0).WithName("مقدار تخفیف").WithMessage("مقدار تخفیف باید بزرگ‌تر از صفر باشد.")
            .LessThanOrEqualTo(100)
            .When(x => x.DiscountType == "Percentage")
            .WithName("مقدار تخفیف").WithMessage("درصد تخفیف نمی‌تواند بیش از ۱۰۰ باشد.");

        RuleFor(x => x.PerUserLimit)
            .GreaterThan(0)
            .When(x => x.PerUserLimit.HasValue)
            .WithName("محدودیت هر کاربر").WithMessage("محدودیت هر کاربر باید بزرگ‌تر از صفر باشد.");

        RuleFor(x => x.Targets)
            .NotEmpty().WithName("اهداف").WithMessage("حداقل یک هدف الزامی است.");

        RuleForEach(x => x.Targets).ChildRules(target =>
        {
            target.RuleFor(t => t.TargetType)
                .NotEmpty().WithName("نوع هدف").WithMessage("نوع هدف الزامی است.")
                .Must(type => type is "Variant" or "Product" or "Category")
                .WithName("نوع هدف").WithMessage("نوع هدف باید Variant، Product یا Category باشد.");

            target.RuleFor(t => t.TargetId)
                .NotEmpty().WithName("شناسه هدف").WithMessage("شناسه هدف الزامی است.");
        });

        RuleForEach(x => x.Quotas).ChildRules(quota =>
        {
            quota.RuleFor(q => q.VariantId)
                .NotEmpty().WithName("شناسه واریانت").WithMessage("شناسه واریانت الزامی است.");

            quota.RuleFor(q => q.Quota)
                .GreaterThan(0).WithName("سهمیه").WithMessage("سهمیه باید بزرگ‌تر از صفر باشد.");
        });
    }
}
