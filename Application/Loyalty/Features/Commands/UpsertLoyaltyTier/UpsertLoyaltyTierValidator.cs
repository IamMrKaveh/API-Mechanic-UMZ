namespace Application.Loyalty.Features.Commands.UpsertLoyaltyTier;

public class UpsertLoyaltyTierValidator : AbstractValidator<UpsertLoyaltyTierCommand>
{
    public UpsertLoyaltyTierValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithName("نام سطح").WithMessage("نام سطح وفاداری الزامی است.")
            .MaximumLength(120).WithName("نام سطح").WithMessage("نام سطح نمی‌تواند بیش از ۱۲۰ کاراکتر باشد.");

        RuleFor(x => x.MinSpend)
            .GreaterThanOrEqualTo(0).WithName("حداقل خرید").WithMessage("حداقل خرید نمی‌تواند منفی باشد.");

        RuleFor(x => x.EarnMultiplier)
            .GreaterThan(0).WithName("ضریب امتیاز").WithMessage("ضریب امتیاز باید بزرگ‌تر از صفر باشد.")
            .LessThanOrEqualTo(10).WithName("ضریب امتیاز").WithMessage("ضریب امتیاز نمی‌تواند بیش از ۱۰ باشد.");

        RuleFor(x => x.EarlyCampaignAccessHours)
            .GreaterThanOrEqualTo(0).WithName("دسترسی زودهنگام").WithMessage("ساعت دسترسی زودهنگام نمی‌تواند منفی باشد.")
            .LessThanOrEqualTo(720).WithName("دسترسی زودهنگام").WithMessage("دسترسی زودهنگام نمی‌تواند بیش از ۷۲۰ ساعت باشد.");
    }
}
