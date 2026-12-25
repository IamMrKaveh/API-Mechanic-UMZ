using Application.Common.Validation;
using Application.Vendor.Features.Shared;
using VendorAggregate = Domain.Vendor.Aggregates.Vendor;

namespace Application.Vendor.Features.Commands.RejectVendor;

public sealed class RejectVendorValidator : AbstractValidator<RejectVendorCommand>
{
    public RejectVendorValidator()
    {
        this.RuleForRequiredId(x => x.Id, "شناسه فروشنده الزامی است.");
        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("دلیل رد درخواست الزامی است.")
            .MaximumLength(VendorAggregate.ReviewNoteMaxLength).WithMessage($"یادداشت بازبینی نمی‌تواند بیش از {VendorAggregate.ReviewNoteMaxLength} کاراکتر باشد.");
        RuleFor(x => x.RowVersion)
            .Must(VendorRowVersion.IsValidBase64).WithMessage("If-Match نامعتبر است.");
    }
}
