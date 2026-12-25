using Application.Common.Validation;
using Application.Vendor.Features.Shared;
using VendorAggregate = Domain.Vendor.Aggregates.Vendor;

namespace Application.Vendor.Features.Commands.UpdateVendorApplication;

public sealed class UpdateVendorApplicationValidator : AbstractValidator<UpdateVendorApplicationCommand>
{
    public UpdateVendorApplicationValidator()
    {
        this.RuleForRequiredId(x => x.Id, "شناسه فروشنده الزامی است.");

        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("نام فروشنده الزامی است.")
            .MaximumLength(VendorAggregate.NameMaxLength).WithMessage($"نام فروشنده نمی‌تواند بیش از {VendorAggregate.NameMaxLength} کاراکتر باشد.");

        RuleFor(x => x.LegalName)
            .NotEmpty().WithMessage("نام قانونی فروشنده الزامی است.")
            .MaximumLength(VendorAggregate.LegalNameMaxLength).WithMessage($"نام قانونی فروشنده نمی‌تواند بیش از {VendorAggregate.LegalNameMaxLength} کاراکتر باشد.");

        RuleFor(x => x.TaxIdentifier)
            .NotEmpty().WithMessage("شناسه مالیاتی الزامی است.")
            .MaximumLength(VendorAggregate.TaxIdentifierMaxLength).WithMessage($"شناسه مالیاتی نمی‌تواند بیش از {VendorAggregate.TaxIdentifierMaxLength} کاراکتر باشد.");

        RuleFor(x => x.EconomicCode)
            .MaximumLength(VendorAggregate.EconomicCodeMaxLength).WithMessage($"کد اقتصادی نمی‌تواند بیش از {VendorAggregate.EconomicCodeMaxLength} کاراکتر باشد.")
            .When(x => !string.IsNullOrWhiteSpace(x.EconomicCode));

        RuleFor(x => x.Address)
            .NotEmpty().WithMessage("نشانی فروشنده الزامی است.")
            .MaximumLength(VendorAggregate.AddressMaxLength).WithMessage($"نشانی فروشنده نمی‌تواند بیش از {VendorAggregate.AddressMaxLength} کاراکتر باشد.");

        RuleFor(x => x.PostalCode)
            .NotEmpty().WithMessage("کد پستی الزامی است.")
            .MaximumLength(VendorAggregate.PostalCodeMaxLength).WithMessage($"کد پستی نمی‌تواند بیش از {VendorAggregate.PostalCodeMaxLength} کاراکتر باشد.");

        RuleFor(x => x.PhoneNumber)
            .NotEmpty().WithMessage("شماره تماس الزامی است.")
            .MaximumLength(VendorAggregate.PhoneNumberMaxLength).WithMessage($"شماره تماس نمی‌تواند بیش از {VendorAggregate.PhoneNumberMaxLength} کاراکتر باشد.");

        RuleFor(x => x.Email)
            .MaximumLength(VendorAggregate.EmailMaxLength).WithMessage($"ایمیل نمی‌تواند بیش از {VendorAggregate.EmailMaxLength} کاراکتر باشد.")
            .EmailAddress().WithMessage("ایمیل معتبر نیست.")
            .When(x => !string.IsNullOrWhiteSpace(x.Email));

        RuleFor(x => x.RowVersion)
            .Must(VendorRowVersion.IsValidBase64).WithMessage("If-Match نامعتبر است.");
    }
}
