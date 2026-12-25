using global::Domain.Vendor.Enums;
using SharedKernel.Abstractions.Interfaces;
using SharedKernel.Exceptions;
using VendorAggregate = global::Domain.Vendor.Aggregates.Vendor;

namespace Tests.Domain.Vendor;

public class VendorDomainTests
{
    private static readonly DateTime Now = new(2026, 12, 25, 12, 0, 0, DateTimeKind.Utc);

    private static VendorAggregate NewVendor(Guid? ownerId = null) => VendorAggregate.Create(
        "  فروشگاه کیمیا  ",
        "شرکت کیمیا شیمی",
        "۱۰۱۰۱۲۳۴۵۶۷",
        " 1234567890123 ",
        "تهران، خیابان انقلاب، پلاک ۱۲",
        "۱۲۳۴۵۶۷۸۹۰",
        "۰۲۱۸۸۷۷۶۶۵۵",
        "Info@Example.COM ",
        ownerId ?? Guid.NewGuid(),
        Now);

    [Fact]
    public void Create_SetsPendingStatusAndAddsOwnerMember()
    {
        var ownerId = Guid.NewGuid();
        var vendor = NewVendor(ownerId);

        vendor.Id.Value.ShouldNotBe(Guid.Empty);
        vendor.Status.ShouldBe(VendorStatus.Pending);
        vendor.Name.ShouldBe("فروشگاه کیمیا");
        vendor.LegalName.ShouldBe("شرکت کیمیا شیمی");
        vendor.TaxIdentifier.ShouldBe("10101234567");
        vendor.EconomicCode.ShouldBe("1234567890123");
        vendor.PostalCode.ShouldBe("1234567890");
        vendor.PhoneNumber.ShouldBe("02188776655");
        vendor.Email.ShouldBe("info@example.com");
        vendor.IsDeleted.ShouldBeFalse();
        vendor.Members.Count.ShouldBe(1);
        vendor.IsOwner(ownerId).ShouldBeTrue();
        vendor.IsMember(ownerId).ShouldBeTrue();
        vendor.IsOwner(Guid.NewGuid()).ShouldBeFalse();
    }

    [Fact]
    public void Vendor_ImplementsSoftDeleteContractWithDefaults()
    {
        var vendor = NewVendor();
        vendor.ShouldBeAssignableTo<ISoftDeletable>();
        vendor.IsDeleted.ShouldBeFalse();
        vendor.DeletedAt.ShouldBeNull();
        vendor.DeletedBy.ShouldBeNull();
    }

    [Theory]
    [InlineData("", "شرکت", "123", "آدرس", "1234567890", "02188776655")]
    [InlineData("نام", "", "123", "آدرس", "1234567890", "02188776655")]
    [InlineData("نام", "شرکت", " ", "آدرس", "1234567890", "02188776655")]
    [InlineData("نام", "شرکت", "123", "", "1234567890", "02188776655")]
    [InlineData("نام", "شرکت", "123", "آدرس", "", "02188776655")]
    [InlineData("نام", "شرکت", "123", "آدرس", "1234567890", "")]
    public void Create_WithMissingRequiredField_Throws(
        string name,
        string legalName,
        string taxIdentifier,
        string address,
        string postalCode,
        string phoneNumber)
    {
        Should.Throw<DomainException>(() => VendorAggregate.Create(
            name, legalName, taxIdentifier, null, address, postalCode, phoneNumber, null, Guid.NewGuid(), Now));
    }

    [Fact]
    public void Create_WithEmptyOwner_Throws()
        => Should.Throw<DomainException>(() => NewVendor(Guid.Empty));

    [Fact]
    public void Create_WithoutOptionalEconomicCodeAndEmail_Succeeds()
    {
        var vendor = VendorAggregate.Create(
            "فروشگاه", "شرکت فروشگاه", "987654", null, "تهران", "12345", "02112345678", null, Guid.NewGuid(), Now);

        vendor.EconomicCode.ShouldBeNull();
        vendor.Email.ShouldBeNull();
    }

    [Fact]
    public void UpdateProfile_WhenPending_UpdatesFieldsAndIncrementsVersion()
    {
        var vendor = NewVendor();
        var version = vendor.Version;
        var later = Now.AddHours(1);

        vendor.UpdateProfile("فروشگاه جدید", "شرکت جدید", "۷۷۷۸۸۸", null, "اصفهان", "۳۱۱۱۱۱۱۱۱۱", "۰۳۱۳۲۲۲۳۳۴۴", null, later);

        vendor.Name.ShouldBe("فروشگاه جدید");
        vendor.TaxIdentifier.ShouldBe("777888");
        vendor.Status.ShouldBe(VendorStatus.Pending);
        vendor.UpdatedAt.ShouldBe(later);
        vendor.Version.ShouldBe(version + 1);
    }

    [Fact]
    public void Reject_ThenUpdateProfile_ResubmitsToPendingAndClearsReviewMetadata()
    {
        var adminId = Guid.NewGuid();
        var vendor = NewVendor();
        vendor.Reject(adminId, "مدارک ناقص است", Now.AddMinutes(5));
        vendor.Status.ShouldBe(VendorStatus.Rejected);
        vendor.ReviewNote.ShouldBe("مدارک ناقص است");

        vendor.UpdateProfile(
            vendor.Name, vendor.LegalName, vendor.TaxIdentifier, vendor.EconomicCode,
            vendor.Address, vendor.PostalCode, vendor.PhoneNumber, vendor.Email, Now.AddHours(2));

        vendor.Status.ShouldBe(VendorStatus.Pending);
        vendor.ReviewNote.ShouldBeNull();
        vendor.ReviewedBy.ShouldBeNull();
        vendor.ReviewedAt.ShouldBeNull();
    }

    [Fact]
    public void UpdateProfile_WhenApprovedOrSuspended_Throws()
    {
        var approved = NewVendor();
        approved.Approve(Guid.NewGuid(), null, Now);
        Should.Throw<DomainException>(() => approved.UpdateProfile(
            approved.Name, approved.LegalName, approved.TaxIdentifier, null,
            approved.Address, approved.PostalCode, approved.PhoneNumber, null, Now));

        var suspended = NewVendor();
        suspended.Approve(Guid.NewGuid(), null, Now);
        suspended.Suspend(Guid.NewGuid(), "تخلف", Now);
        Should.Throw<DomainException>(() => suspended.UpdateProfile(
            suspended.Name, suspended.LegalName, suspended.TaxIdentifier, null,
            suspended.Address, suspended.PostalCode, suspended.PhoneNumber, null, Now));
    }

    [Fact]
    public void Approve_WhenPending_SetsApprovedMetadata()
    {
        var reviewer = Guid.NewGuid();
        var vendor = NewVendor();
        var reviewedAt = Now.AddMinutes(10);

        vendor.Approve(reviewer, "  مدارک معتبر  ", reviewedAt);

        vendor.Status.ShouldBe(VendorStatus.Approved);
        vendor.ReviewedBy.ShouldBe(reviewer);
        vendor.ReviewedAt.ShouldBe(reviewedAt);
        vendor.ReviewNote.ShouldBe("مدارک معتبر");
    }

    [Theory]
    [InlineData(VendorStatus.Approved)]
    [InlineData(VendorStatus.Rejected)]
    [InlineData(VendorStatus.Suspended)]
    public void Approve_WhenNotPending_Throws(VendorStatus status)
    {
        var vendor = VendorAtStatus(status);
        Should.Throw<DomainException>(() => vendor.Approve(Guid.NewGuid(), null, Now));
    }

    [Fact]
    public void Reject_WithEmptyReason_Throws()
    {
        var vendor = NewVendor();
        Should.Throw<DomainException>(() => vendor.Reject(Guid.NewGuid(), "   ", Now));
        vendor.Status.ShouldBe(VendorStatus.Pending);
    }

    [Fact]
    public void Reject_WhenApproved_Throws()
    {
        var vendor = NewVendor();
        vendor.Approve(Guid.NewGuid(), null, Now);
        Should.Throw<DomainException>(() => vendor.Reject(Guid.NewGuid(), "دلیل", Now));
    }

    [Fact]
    public void Suspend_FromApproved_Succeeds_AndFromPending_Throws()
    {
        var approved = NewVendor();
        approved.Approve(Guid.NewGuid(), null, Now);
        approved.Suspend(Guid.NewGuid(), "شکایت تائیدشده", Now.AddMinutes(30));
        approved.Status.ShouldBe(VendorStatus.Suspended);
        approved.ReviewNote.ShouldBe("شکایت تائیدشده");

        var pending = NewVendor();
        Should.Throw<DomainException>(() => pending.Suspend(Guid.NewGuid(), "دلیل", Now));
    }

    [Fact]
    public void Suspend_WithEmptyReason_Throws()
    {
        var vendor = NewVendor();
        vendor.Approve(Guid.NewGuid(), null, Now);
        Should.Throw<DomainException>(() => vendor.Suspend(Guid.NewGuid(), "", Now));
        vendor.Status.ShouldBe(VendorStatus.Approved);
    }

    [Fact]
    public void AddMember_AddsNonOwnerMember_AndDuplicateThrows()
    {
        var vendor = NewVendor();
        var memberId = Guid.NewGuid();
        var ownerId = vendor.Members.Single().UserId;

        vendor.AddMember(memberId, Now.AddMinutes(1));

        vendor.IsMember(memberId).ShouldBeTrue();
        vendor.IsOwner(memberId).ShouldBeFalse();
        vendor.IsOwner(ownerId).ShouldBeTrue();
        vendor.Members.Single(m => m.UserId == memberId).Role.ShouldBe(VendorMemberRole.Member);

        Should.Throw<DomainException>(() => vendor.AddMember(memberId, Now));
        Should.Throw<DomainException>(() => vendor.AddMember(ownerId, Now));
        Should.Throw<DomainException>(() => vendor.AddMember(Guid.Empty, Now));
    }

    [Theory]
    [InlineData(VendorStatus.Rejected)]
    [InlineData(VendorStatus.Suspended)]
    public void AddMember_WhenRejectedOrSuspended_Throws(VendorStatus status)
    {
        var vendor = VendorAtStatus(status);
        Should.Throw<DomainException>(() => vendor.AddMember(Guid.NewGuid(), Now));
    }

    [Fact]
    public void RemoveMember_RemovesNonOwner_AndProtectsOwner()
    {
        var vendor = NewVendor();
        var ownerId = vendor.Members.Single().UserId;
        var memberId = Guid.NewGuid();
        vendor.AddMember(memberId, Now);

        vendor.RemoveMember(memberId, Now.AddMinutes(5));

        vendor.IsMember(memberId).ShouldBeFalse();
        vendor.Members.Count.ShouldBe(1);
        Should.Throw<DomainException>(() => vendor.RemoveMember(ownerId, Now));
        Should.Throw<DomainException>(() => vendor.RemoveMember(memberId, Now));
    }

    private static VendorAggregate VendorAtStatus(VendorStatus status)
    {
        var vendor = NewVendor();
        var admin = Guid.NewGuid();
        switch (status)
        {
            case VendorStatus.Approved:
                vendor.Approve(admin, null, Now);
                break;
            case VendorStatus.Rejected:
                vendor.Reject(admin, "رد شده", Now);
                break;
            case VendorStatus.Suspended:
                vendor.Approve(admin, null, Now);
                vendor.Suspend(admin, "تعلیق شده", Now);
                break;
        }

        return vendor;
    }
}
