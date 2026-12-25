using Application.Common.Validation;
using Application.Vendor.Features.Shared;
using VendorAggregate = Domain.Vendor.Aggregates.Vendor;

namespace Application.Vendor.Features.Commands.ApproveVendor;

public sealed class ApproveVendorValidator : AbstractValidator<ApproveVendorCommand>
{
    public ApproveVendorValidator()
    {
        this.RuleForRequiredId(x => x.Id, "شناسه فروشنده الزامی است.");
        RuleFor(x => x.Note)
            .MaximumLength(VendorAggregate.ReviewNoteMaxLength).WithMessage($"یادداشت بازبینی نمی‌تواند بیش از {VendorAggregate.ReviewNoteMaxLength} کاراکتر باشد.")
            .When(x => !string.IsNullOrWhiteSpace(x.Note));
        RuleFor(x => x.RowVersion)
            .Must(VendorRowVersion.IsValidBase64).WithMessage("If-Match نامعتبر است.");
    }
}
