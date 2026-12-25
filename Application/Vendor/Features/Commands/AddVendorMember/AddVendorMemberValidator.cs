using Application.Common.Validation;
using Application.Vendor.Features.Shared;

namespace Application.Vendor.Features.Commands.AddVendorMember;

public sealed class AddVendorMemberValidator : AbstractValidator<AddVendorMemberCommand>
{
    public AddVendorMemberValidator()
    {
        this.RuleForRequiredId(x => x.VendorId, "شناسه فروشنده الزامی است.");
        this.RuleForRequiredId(x => x.UserId, "شناسه کاربر عضو الزامی است.");
        RuleFor(x => x.RowVersion)
            .Must(VendorRowVersion.IsValidBase64).WithMessage("If-Match نامعتبر است.");
    }
}
