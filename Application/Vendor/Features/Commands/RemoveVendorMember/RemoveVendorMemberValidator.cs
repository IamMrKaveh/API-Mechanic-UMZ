using Application.Common.Validation;
using Application.Vendor.Features.Shared;

namespace Application.Vendor.Features.Commands.RemoveVendorMember;

public sealed class RemoveVendorMemberValidator : AbstractValidator<RemoveVendorMemberCommand>
{
    public RemoveVendorMemberValidator()
    {
        this.RuleForRequiredId(x => x.VendorId, "شناسه فروشنده الزامی است.");
        this.RuleForRequiredId(x => x.UserId, "شناسه کاربر عضو الزامی است.");
        RuleFor(x => x.RowVersion)
            .Must(VendorRowVersion.IsValidBase64).WithMessage("If-Match نامعتبر است.");
    }
}
