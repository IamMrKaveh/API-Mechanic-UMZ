using Application.Common.Validation;
using Application.Vendor.Features.Shared;
using VendorAggregate = Domain.Vendor.Aggregates.Vendor;

namespace Application.Vendor.Features.Commands.SuspendVendor;

public sealed class SuspendVendorValidator : AbstractValidator<SuspendVendorCommand>
{
    public SuspendVendorValidator()
    {
        this.RuleForRequiredId(x => x.Id, "شناسه فروشنده الزامی است.");
        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("دلیل تعلیق فروشنده الزامی است.")
            .MaximumLength(VendorAggregate.ReviewNoteMaxLength).WithMessage($"یادداشت بازبینی نمی‌تواند بیش از {VendorAggregate.ReviewNoteMaxLength} کاراکتر باشد.");
        RuleFor(x => x.RowVersion)
            .Must(VendorRowVersion.IsValidBase64).WithMessage("If-Match نامعتبر است.");
    }
}
