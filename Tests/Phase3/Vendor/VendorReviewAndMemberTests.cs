using Application.Vendor.Features.Commands.AddVendorMember;
using Application.Vendor.Features.Commands.ApproveVendor;
using Application.Vendor.Features.Commands.RemoveVendorMember;
using Application.Vendor.Features.Commands.RejectVendor;
using Application.Vendor.Features.Commands.SuspendVendor;
using global::Domain.User.Interfaces;
using global::Domain.Vendor.Interfaces;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;
using VendorAggregate = global::Domain.Vendor.Aggregates.Vendor;

namespace Tests.Phase3.Vendor;

public class VendorReviewAndMemberTests
{
    private static readonly DateTime Now = new(2026, 12, 25, 10, 0, 0, DateTimeKind.Utc);

    private readonly IVendorRepository _repository = Substitute.For<IVendorRepository>();
    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
    private readonly IAuditService _audit = Substitute.For<IAuditService>();
    private readonly IFeatureManager _features = Substitute.For<IFeatureManager>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();

    public VendorReviewAndMemberTests()
    {
        _features.IsEnabledAsync(FeatureFlags.Marketplace).Returns(true);
        _clock.UtcNow.Returns(Now);
        _currentUser.UserId.Returns(Guid.NewGuid());
        _currentUser.IsAdmin.Returns(true);
        _repository.GetRowVersion(Arg.Any<VendorAggregate>()).Returns([4, 5, 6]);
    }

    [Fact]
    public async Task Approve_ByAdmin_ApprovesAndWritesAuditWithoutPersonalData()
    {
        var vendor = NewVendor("شناسه-مالیاتی-محرمانه");
        _repository.GetByIdAsync(vendor.Id, Arg.Any<CancellationToken>()).Returns(vendor);

        var result = await new ApproveVendorHandler(
            _repository, _unitOfWork, _currentUser, _audit, _features, _clock)
            .Handle(new ApproveVendorCommand(vendor.Id.Value, "یادداشت داخلی محرمانه", null), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Status.ShouldBe("Approved");
        result.Value.ReviewedBy.ShouldBe(_currentUser.UserId);
        await _audit.Received(1).LogAsync(
            "Vendor", "ApproveVendor", Arg.Any<IpAddress>(),
            Arg.Any<global::Domain.User.ValueObjects.UserId?>(), Arg.Any<string?>(), Arg.Any<string?>(),
            Arg.Is<string?>(s => s != null &&
                !s.Contains("شناسه-مالیاتی-محرمانه") &&
                !s.Contains("یادداشت داخلی محرمانه")),
            Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Review_Commands_RequireAdminWhenInvokedDirectly()
    {
        _currentUser.IsAdmin.Returns(false);
        var vendor = NewVendor("123456");
        _repository.GetByIdAsync(vendor.Id, Arg.Any<CancellationToken>()).Returns(vendor);

        var approve = await new ApproveVendorHandler(
            _repository, _unitOfWork, _currentUser, _audit, _features, _clock)
            .Handle(new ApproveVendorCommand(vendor.Id.Value, null, null), CancellationToken.None);
        var reject = await new RejectVendorHandler(
            _repository, _unitOfWork, _currentUser, _audit, _features, _clock)
            .Handle(new RejectVendorCommand(vendor.Id.Value, "دلیل", null), CancellationToken.None);
        var suspend = await new SuspendVendorHandler(
            _repository, _unitOfWork, _currentUser, _audit, _features, _clock)
            .Handle(new SuspendVendorCommand(vendor.Id.Value, "دلیل", null), CancellationToken.None);

        approve.Error.Type.ShouldBe(ErrorType.Forbidden);
        reject.Error.Type.ShouldBe(ErrorType.Forbidden);
        suspend.Error.Type.ShouldBe(ErrorType.Forbidden);
        vendor.Status.ShouldBe(global::Domain.Vendor.Enums.VendorStatus.Pending);
        _repository.DidNotReceive().Update(Arg.Any<VendorAggregate>(), Arg.Any<byte[]?>());
    }

    [Fact]
    public async Task Review_Commands_WhenFlagOff_ReturnDisabledFailure()
    {
        _features.IsEnabledAsync(FeatureFlags.Marketplace).Returns(false);

        var approve = await new ApproveVendorHandler(
            _repository, _unitOfWork, _currentUser, _audit, _features, _clock)
            .Handle(new ApproveVendorCommand(Guid.NewGuid(), null, null), CancellationToken.None);
        var reject = await new RejectVendorHandler(
            _repository, _unitOfWork, _currentUser, _audit, _features, _clock)
            .Handle(new RejectVendorCommand(Guid.NewGuid(), "دلیل", null), CancellationToken.None);
        var suspend = await new SuspendVendorHandler(
            _repository, _unitOfWork, _currentUser, _audit, _features, _clock)
            .Handle(new SuspendVendorCommand(Guid.NewGuid(), "دلیل", null), CancellationToken.None);

        approve.IsFailure.ShouldBeTrue();
        reject.IsFailure.ShouldBeTrue();
        suspend.IsFailure.ShouldBeTrue();
        await _repository.DidNotReceive().GetByIdAsync(Arg.Any<global::Domain.Vendor.ValueObjects.VendorId>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Approve_WhenAlreadyApproved_ReturnsBusinessRuleFailure()
    {
        var vendor = NewVendor("123456");
        vendor.Approve(Guid.NewGuid(), null, Now);
        _repository.GetByIdAsync(vendor.Id, Arg.Any<CancellationToken>()).Returns(vendor);

        var result = await new ApproveVendorHandler(
            _repository, _unitOfWork, _currentUser, _audit, _features, _clock)
            .Handle(new ApproveVendorCommand(vendor.Id.Value, null, null), CancellationToken.None);

        result.Error.Type.ShouldBe(ErrorType.BusinessRule);
    }

    [Fact]
    public async Task Reject_FromPending_SetsRejectedWithReason()
    {
        var vendor = NewVendor("123456");
        _repository.GetByIdAsync(vendor.Id, Arg.Any<CancellationToken>()).Returns(vendor);

        var result = await new RejectVendorHandler(
            _repository, _unitOfWork, _currentUser, _audit, _features, _clock)
            .Handle(new RejectVendorCommand(vendor.Id.Value, "مدارک معتبر نیست", null), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Status.ShouldBe("Rejected");
        result.Value.ReviewNote.ShouldBe("مدارک معتبر نیست");
    }

    [Fact]
    public async Task Suspend_FromApproved_SetsSuspended()
    {
        var vendor = NewVendor("123456");
        vendor.Approve(Guid.NewGuid(), null, Now);
        _repository.GetByIdAsync(vendor.Id, Arg.Any<CancellationToken>()).Returns(vendor);

        var result = await new SuspendVendorHandler(
            _repository, _unitOfWork, _currentUser, _audit, _features, _clock)
            .Handle(new SuspendVendorCommand(vendor.Id.Value, "تخلف از قوانین", null), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Status.ShouldBe("Suspended");
    }

    [Fact]
    public async Task Review_WhenVendorMissing_ReturnsNotFound_AndWithBadIfMatch_ReturnsValidation()
    {
        _repository.GetByIdAsync(Arg.Any<global::Domain.Vendor.ValueObjects.VendorId>(), Arg.Any<CancellationToken>())
            .Returns((VendorAggregate?)null);

        var missing = await new ApproveVendorHandler(
            _repository, _unitOfWork, _currentUser, _audit, _features, _clock)
            .Handle(new ApproveVendorCommand(Guid.NewGuid(), null, null), CancellationToken.None);
        missing.Error.Type.ShouldBe(ErrorType.NotFound);

        var vendor = NewVendor("123456");
        _repository.GetByIdAsync(vendor.Id, Arg.Any<CancellationToken>()).Returns(vendor);
        var badIfMatch = await new ApproveVendorHandler(
            _repository, _unitOfWork, _currentUser, _audit, _features, _clock)
            .Handle(new ApproveVendorCommand(vendor.Id.Value, null, "%%%"), CancellationToken.None);
        badIfMatch.Error.Type.ShouldBe(ErrorType.Validation);
    }

    [Fact]
    public void ReviewValidators_EnforceIdsLengthsAndReasons()
    {
        new ApproveVendorValidator().Validate(new ApproveVendorCommand(Guid.Empty, null, null)).IsValid.ShouldBeFalse();
        new ApproveVendorValidator().Validate(new ApproveVendorCommand(Guid.NewGuid(), new string('ن', 501), null)).IsValid.ShouldBeFalse();
        new RejectVendorValidator().Validate(new RejectVendorCommand(Guid.NewGuid(), "", null)).IsValid.ShouldBeFalse();
        new RejectVendorValidator().Validate(new RejectVendorCommand(Guid.NewGuid(), "دلیل", null)).IsValid.ShouldBeTrue();
        new SuspendVendorValidator().Validate(new SuspendVendorCommand(Guid.NewGuid(), "   ", null)).IsValid.ShouldBeFalse();
        new SuspendVendorValidator().Validate(new SuspendVendorCommand(Guid.NewGuid(), "دلیل", "@@")).IsValid.ShouldBeFalse();
    }

    [Fact]
    public async Task AddMember_ByOwner_AddsActiveUser()
    {
        var ownerId = _currentUser.UserId!.Value;
        _currentUser.IsAdmin.Returns(false);
        var vendor = NewVendor("123456", ownerId);
        var memberId = Guid.NewGuid();
        _repository.GetByIdAsync(vendor.Id, Arg.Any<CancellationToken>()).Returns(vendor);
        _users.GetActiveByIdAsync(Arg.Any<global::Domain.User.ValueObjects.UserId>(), Arg.Any<CancellationToken>())
            .Returns(new UserBuilder().Build());

        var result = await new AddVendorMemberHandler(
            _repository, _users, _unitOfWork, _currentUser, _audit, _features, _clock)
            .Handle(new AddVendorMemberCommand(vendor.Id.Value, memberId, null), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Members.Count.ShouldBe(2);
        result.Value.Members.ShouldContain(m => m.UserId == memberId && m.Role == "Member");
        result.Value.Members.ShouldContain(m => m.UserId == ownerId && m.Role == "Owner");
    }

    [Fact]
    public async Task AddAndRemoveMember_EnforceOwnershipAndHideFromOutsiders()
    {
        var ownerA = Guid.NewGuid();
        var memberUser = Guid.NewGuid();
        var vendorA = NewVendor("111", ownerA);
        vendorA.AddMember(memberUser, Now);
        _repository.GetByIdAsync(vendorA.Id, Arg.Any<CancellationToken>()).Returns(vendorA);
        _users.GetActiveByIdAsync(Arg.Any<global::Domain.User.ValueObjects.UserId>(), Arg.Any<CancellationToken>())
            .Returns(new UserBuilder().Build());

        _currentUser.IsAdmin.Returns(false);

        _currentUser.UserId.Returns(Guid.NewGuid());
        var outsiderAdd = await new AddVendorMemberHandler(
            _repository, _users, _unitOfWork, _currentUser, _audit, _features, _clock)
            .Handle(new AddVendorMemberCommand(vendorA.Id.Value, Guid.NewGuid(), null), CancellationToken.None);
        outsiderAdd.Error.Type.ShouldBe(ErrorType.NotFound);

        _currentUser.UserId.Returns(memberUser);
        var nonOwnerMemberAdd = await new AddVendorMemberHandler(
            _repository, _users, _unitOfWork, _currentUser, _audit, _features, _clock)
            .Handle(new AddVendorMemberCommand(vendorA.Id.Value, Guid.NewGuid(), null), CancellationToken.None);
        nonOwnerMemberAdd.Error.Type.ShouldBe(ErrorType.Forbidden);

        var nonOwnerMemberRemove = await new RemoveVendorMemberHandler(
            _repository, _unitOfWork, _currentUser, _audit, _features, _clock)
            .Handle(new RemoveVendorMemberCommand(vendorA.Id.Value, memberUser, null), CancellationToken.None);
        nonOwnerMemberRemove.Error.Type.ShouldBe(ErrorType.Forbidden);

        _repository.DidNotReceive().Update(Arg.Any<VendorAggregate>(), Arg.Any<byte[]?>());

        _currentUser.UserId.Returns(ownerA);
        var removeOk = await new RemoveVendorMemberHandler(
            _repository, _unitOfWork, _currentUser, _audit, _features, _clock)
            .Handle(new RemoveVendorMemberCommand(vendorA.Id.Value, memberUser, null), CancellationToken.None);
        removeOk.IsSuccess.ShouldBeTrue();
        removeOk.Value.Members.Count.ShouldBe(1);
    }

    [Fact]
    public async Task AddAndRemoveMember_ByAdminOnAnyVendor_AreAllowed_AndOwnerCannotBeRemoved()
    {
        var adminId = Guid.NewGuid();
        _currentUser.UserId.Returns(adminId);
        _currentUser.IsAdmin.Returns(true);
        var vendor = NewVendor("123456", Guid.NewGuid());
        var memberId = Guid.NewGuid();
        _repository.GetByIdAsync(vendor.Id, Arg.Any<CancellationToken>()).Returns(vendor);
        _users.GetActiveByIdAsync(Arg.Any<global::Domain.User.ValueObjects.UserId>(), Arg.Any<CancellationToken>())
            .Returns(new UserBuilder().Build());

        var added = await new AddVendorMemberHandler(
            _repository, _users, _unitOfWork, _currentUser, _audit, _features, _clock)
            .Handle(new AddVendorMemberCommand(vendor.Id.Value, memberId, null), CancellationToken.None);
        added.IsSuccess.ShouldBeTrue();

        var removeMember = await new RemoveVendorMemberHandler(
            _repository, _unitOfWork, _currentUser, _audit, _features, _clock)
            .Handle(new RemoveVendorMemberCommand(vendor.Id.Value, memberId, null), CancellationToken.None);
        removeMember.IsSuccess.ShouldBeTrue();

        var ownerId = vendor.Members.Single().UserId;
        var removeOwner = await new RemoveVendorMemberHandler(
            _repository, _unitOfWork, _currentUser, _audit, _features, _clock)
            .Handle(new RemoveVendorMemberCommand(vendor.Id.Value, ownerId, null), CancellationToken.None);
        removeOwner.Error.Type.ShouldBe(ErrorType.BusinessRule);
    }

    [Fact]
    public async Task AddMember_WhenTargetUserMissingOrInactive_ReturnsNotFound()
    {
        var ownerId = Guid.NewGuid();
        _currentUser.UserId.Returns(ownerId);
        _currentUser.IsAdmin.Returns(false);
        var vendor = NewVendor("123456", ownerId);
        _repository.GetByIdAsync(vendor.Id, Arg.Any<CancellationToken>()).Returns(vendor);
        _users.GetActiveByIdAsync(Arg.Any<global::Domain.User.ValueObjects.UserId>(), Arg.Any<CancellationToken>())
            .Returns((global::Domain.User.Aggregates.User?)null);

        var result = await new AddVendorMemberHandler(
            _repository, _users, _unitOfWork, _currentUser, _audit, _features, _clock)
            .Handle(new AddVendorMemberCommand(vendor.Id.Value, Guid.NewGuid(), null), CancellationToken.None);

        result.Error.Type.ShouldBe(ErrorType.NotFound);
        vendor.Members.Count.ShouldBe(1);
    }

    [Fact]
    public void MemberValidators_RejectEmptyIds()
    {
        new AddVendorMemberValidator().Validate(new AddVendorMemberCommand(Guid.NewGuid(), Guid.Empty, null)).IsValid.ShouldBeFalse();
        new AddVendorMemberValidator().Validate(new AddVendorMemberCommand(Guid.Empty, Guid.NewGuid(), null)).IsValid.ShouldBeFalse();
        new RemoveVendorMemberValidator().Validate(new RemoveVendorMemberCommand(Guid.NewGuid(), Guid.Empty, null)).IsValid.ShouldBeFalse();
        new RemoveVendorMemberValidator().Validate(new RemoveVendorMemberCommand(Guid.NewGuid(), Guid.NewGuid(), "??")).IsValid.ShouldBeFalse();
    }

    private static VendorAggregate NewVendor(string taxId, Guid? ownerId = null) => VendorAggregate.Create(
        "فروشنده آزمون", "شرکت آزمون", taxId, null, "تهران", "1234567890", "02112345678", null,
        ownerId ?? Guid.NewGuid(), Now);
}
