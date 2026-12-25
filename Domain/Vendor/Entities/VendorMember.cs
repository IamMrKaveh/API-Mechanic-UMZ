using Domain.Vendor.Enums;
using Domain.Vendor.ValueObjects;

namespace Domain.Vendor.Entities;

public sealed class VendorMember : Entity<VendorMemberId>
{
    private VendorMember()
    { }

    public VendorId VendorId { get; private set; } = default!;
    public Guid UserId { get; private set; }
    public VendorMemberRole Role { get; private set; }
    public DateTime AddedAt { get; private set; }

    public static VendorMember Create(VendorId vendorId, Guid userId, VendorMemberRole role, DateTime now)
    {
        if (vendorId is null)
            throw new DomainException("شناسه فروشنده الزامی است.");

        if (userId == Guid.Empty)
            throw new DomainException("شناسه کاربر عضو الزامی است.");

        return new VendorMember
        {
            Id = VendorMemberId.NewId(),
            VendorId = vendorId,
            UserId = userId,
            Role = role,
            AddedAt = now
        };
    }
}
