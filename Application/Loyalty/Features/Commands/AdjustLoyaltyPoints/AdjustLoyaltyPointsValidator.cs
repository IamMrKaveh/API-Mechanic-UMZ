namespace Application.Loyalty.Features.Commands.AdjustLoyaltyPoints;

public class AdjustLoyaltyPointsValidator : AbstractValidator<AdjustLoyaltyPointsCommand>
{
    public AdjustLoyaltyPointsValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty().WithName("شناسه کاربر").WithMessage("شناسه کاربر الزامی است.");

        RuleFor(x => x.Points)
            .NotEqual(0).WithName("مقدار امتیاز").WithMessage("مقدار تعدیل نمی‌تواند صفر باشد.");

        RuleFor(x => x.Reason)
            .NotEmpty().WithName("علت").WithMessage("علت تعدیل امتیاز الزامی است.")
            .MaximumLength(500).WithName("علت").WithMessage("علت نمی‌تواند بیش از ۵۰۰ کاراکتر باشد.");
    }
}
