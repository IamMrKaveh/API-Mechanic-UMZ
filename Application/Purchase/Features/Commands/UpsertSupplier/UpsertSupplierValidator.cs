namespace Application.Purchase.Features.Commands.UpsertSupplier;

public class UpsertSupplierValidator : AbstractValidator<UpsertSupplierCommand>
{
    public UpsertSupplierValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithName("نام تأمین‌کننده").WithMessage("نام تأمین‌کننده الزامی است.")
            .MaximumLength(200).WithName("نام تأمین‌کننده").WithMessage("نام تأمین‌کننده نمی‌تواند بیش از ۲۰۰ کاراکتر باشد.");

        RuleFor(x => x.ContactName)
            .MaximumLength(200).WithName("نام رابط").WithMessage("نام رابط نمی‌تواند بیش از ۲۰۰ کاراکتر باشد.");

        RuleFor(x => x.PhoneNumber)
            .MaximumLength(30).WithName("شماره تماس").WithMessage("شماره تماس نمی‌تواند بیش از ۳۰ کاراکتر باشد.");

        RuleFor(x => x.Email)
            .EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email))
            .WithName("ایمیل").WithMessage("ایمیل معتبر نیست.");

        RuleFor(x => x.LeadTimeDays)
            .GreaterThanOrEqualTo(0).When(x => x.LeadTimeDays.HasValue)
            .WithName("مدت تحویل").WithMessage("مدت تحویل نمی‌تواند منفی باشد.");
    }
}
