namespace Application.Tax.Features.Commands.UpsertSellerIdentity;

public class UpsertSellerIdentityValidator : AbstractValidator<UpsertSellerIdentityCommand>
{
    public UpsertSellerIdentityValidator()
    {
        RuleFor(x => x.SellerKey)
            .NotEmpty().WithName("کلید فروشنده").WithMessage("کلید فروشنده الزامی است.")
            .MaximumLength(64).WithName("کلید فروشنده").WithMessage("کلید فروشنده نمی‌تواند بیش از ۶۴ کاراکتر باشد.");

        RuleFor(x => x.LegalName)
            .NotEmpty().WithName("نام قانونی").WithMessage("نام قانونی فروشنده الزامی است.")
            .MaximumLength(200).WithName("نام قانونی").WithMessage("نام قانونی نمی‌تواند بیش از ۲۰۰ کاراکتر باشد.");

        RuleFor(x => x.TaxIdentifier)
            .NotEmpty().WithName("شناسه مالیاتی").WithMessage("شناسه مالیاتی الزامی است.")
            .MaximumLength(64).WithName("شناسه مالیاتی").WithMessage("شناسه مالیاتی نمی‌تواند بیش از ۶۴ کاراکتر باشد.");

        RuleFor(x => x.EconomicCode)
            .MaximumLength(64).WithName("کد اقتصادی").WithMessage("کد اقتصادی نمی‌تواند بیش از ۶۴ کاراکتر باشد.");

        RuleFor(x => x.Address)
            .NotEmpty().WithName("نشانی").WithMessage("نشانی فروشنده الزامی است.")
            .MaximumLength(500).WithName("نشانی").WithMessage("نشانی نمی‌تواند بیش از ۵۰۰ کاراکتر باشد.");

        RuleFor(x => x.PostalCode)
            .NotEmpty().WithName("کد پستی").WithMessage("کد پستی فروشنده الزامی است.")
            .MaximumLength(20).WithName("کد پستی").WithMessage("کد پستی نمی‌تواند بیش از ۲۰ کاراکتر باشد.");

        RuleFor(x => x.PhoneNumber)
            .NotEmpty().WithName("شماره تماس").WithMessage("شماره تماس فروشنده الزامی است.")
            .MaximumLength(30).WithName("شماره تماس").WithMessage("شماره تماس نمی‌تواند بیش از ۳۰ کاراکتر باشد.");

        RuleFor(x => x.Email)
            .EmailAddress().When(x => !string.IsNullOrWhiteSpace(x.Email))
            .WithName("ایمیل").WithMessage("ایمیل معتبر نیست.");
    }
}
