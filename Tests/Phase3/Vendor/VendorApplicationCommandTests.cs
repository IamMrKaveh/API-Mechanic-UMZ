using Application.Audit.Contracts;
using Application.Security.Contracts;
using Application.Vendor.Features.Commands.SubmitVendorApplication;
using Application.Vendor.Features.Commands.UpdateVendorApplication;
using global::Domain.Vendor.Interfaces;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;
using VendorAggregate = global::Domain.Vendor.Aggregates.Vendor;

namespace Tests.Phase3.Vendor;

public class VendorApplicationCommandTests
{
    private static readonly DateTime Now = new(2026, 12, 25, 9, 0, 0, DateTimeKind.Utc);

    private readonly IVendorRepository _repository = Substitute.For<IVendorRepository>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly ICurrentUserService _currentUser = Substitute.For<ICurrentUserService>();
    private readonly IRateLimitService _rateLimit = Substitute.For<IRateLimitService>();
    private readonly IAuditService _audit = Substitute.For<IAuditService>();
    private readonly IFeatureManager _features = Substitute.For<IFeatureManager>();
    private readonly IDateTimeProvider _clock = Substitute.For<IDateTimeProvider>();

    public VendorApplicationCommandTests()
    {
        _features.IsEnabledAsync(FeatureFlags.Marketplace).Returns(true);
        _clock.UtcNow.Returns(Now);
        _currentUser.UserId.Returns(Guid.NewGuid());
        _currentUser.IsAdmin.Returns(false);
        _rateLimit.IsLimitedAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<int>())
            .Returns(Task.FromResult((false, (TimeSpan?)null)));
    }

    [Fact]
    public async Task Submit_WhenValid_CreatesPendingVendorOwnedByCurrentUser()
    {
        var ownerId = _currentUser.UserId!.Value;
        _repository.AddAsync(Arg.Any<VendorAggregate>(), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);
        _repository.GetRowVersion(Arg.Any<VendorAggregate>()).Returns([1, 2, 3]);

        var handler = SubmitHandler();
        var result = await handler.Handle(ValidSubmit(), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Status.ShouldBe("Pending");
        result.Value.TaxIdentifier.ShouldBe("10101010101");
        result.Value.RowVersion.ShouldNotBeNull();
        result.Value.Members.Count.ShouldBe(1);
        result.Value.Members[0].UserId.ShouldBe(ownerId);
        result.Value.Members[0].Role.ShouldBe("Owner");
        await _repository.Received(1).AddAsync(Arg.Any<VendorAggregate>(), Arg.Any<CancellationToken>());
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _audit.Received(1).LogAsync(
            "Vendor", "SubmitVendorApplication", Arg.Any<IpAddress>(),
            Arg.Any<global::Domain.User.ValueObjects.UserId?>(), Arg.Any<string?>(), Arg.Any<string?>(),
            Arg.Is<string?>(s => s != null && !s.Contains("10101010101")), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Submit_WhenFlagOff_DoesNothing()
    {
        _features.IsEnabledAsync(FeatureFlags.Marketplace).Returns(false);

        var result = await SubmitHandler().Handle(ValidSubmit(), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        await _repository.DidNotReceive().AddAsync(Arg.Any<VendorAggregate>(), Arg.Any<CancellationToken>());
        await _rateLimit.DidNotReceiveWithAnyArgs().IsLimitedAsync(default!, default, default);
    }

    [Fact]
    public async Task Submit_WhenUnauthenticated_ReturnsUnauthorized()
    {
        _currentUser.UserId.Returns((Guid?)null);

        var result = await SubmitHandler().Handle(ValidSubmit(), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Type.ShouldBe(ErrorType.Unauthorized);
        await _repository.DidNotReceive().AddAsync(Arg.Any<VendorAggregate>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Submit_WhenRateLimited_ReturnsRateLimitExceeded()
    {
        _rateLimit.IsLimitedAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<int>())
            .Returns(Task.FromResult((true, (TimeSpan?)TimeSpan.FromMinutes(5))));

        var result = await SubmitHandler().Handle(ValidSubmit(), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Type.ShouldBe(ErrorType.RateLimitExceeded);
        await _repository.DidNotReceive().AddAsync(Arg.Any<VendorAggregate>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Submit_WhenUserAlreadyOwnsVendor_ReturnsConflict()
    {
        _repository.OwnerHasVendorAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(true);

        var result = await SubmitHandler().Handle(ValidSubmit(), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Type.ShouldBe(ErrorType.Conflict);
        await _repository.DidNotReceive().AddAsync(Arg.Any<VendorAggregate>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Submit_WhenTaxIdentifierExists_ReturnsConflict()
    {
        _repository.OwnerHasVendorAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(false);
        _repository.TaxIdentifierExistsAsync("10101010101", null, Arg.Any<CancellationToken>()).Returns(true);

        var result = await SubmitHandler().Handle(ValidSubmit() with { TaxIdentifier = "۱۰۱۰۱۰۱۰۱۰۱" }, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Type.ShouldBe(ErrorType.Conflict);
        await _repository.Received(1).TaxIdentifierExistsAsync("10101010101", null, Arg.Any<CancellationToken>());
        await _repository.DidNotReceive().AddAsync(Arg.Any<VendorAggregate>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Submit_WhenDomainRejectsInput_ReturnsBusinessRuleFailure()
    {
        var result = await SubmitHandler().Handle(ValidSubmit() with { LegalName = "  " }, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Type.ShouldBe(ErrorType.BusinessRule);
    }

    [Fact]
    public void SubmitValidator_RejectsInvalidInput()
    {
        var validator = new SubmitVendorApplicationValidator();

        validator.Validate(ValidSubmit()).IsValid.ShouldBeTrue();
        validator.Validate(ValidSubmit() with { Name = "" }).IsValid.ShouldBeFalse();
        validator.Validate(ValidSubmit() with { TaxIdentifier = "" }).IsValid.ShouldBeFalse();
        validator.Validate(ValidSubmit() with { Address = "" }).IsValid.ShouldBeFalse();
        validator.Validate(ValidSubmit() with { PostalCode = "" }).IsValid.ShouldBeFalse();
        validator.Validate(ValidSubmit() with { PhoneNumber = "" }).IsValid.ShouldBeFalse();
        validator.Validate(ValidSubmit() with { Email = "not-an-email" }).IsValid.ShouldBeFalse();
        validator.Validate(ValidSubmit() with { Name = new string('ا', VendorAggregate.NameMaxLength + 1) }).IsValid.ShouldBeFalse();
    }

    [Fact]
    public async Task Update_WhenOwnerAndPending_UpdatesAndPassesIfMatchBytes()
    {
        var ownerId = _currentUser.UserId!.Value;
        var vendor = VendorAggregate.Create(
            "فروشگاه قدیم", "شرکت قدیم", "222333444", null, "تهران", "1234567890", "02112345678", null, ownerId, Now);
        var rowVersion = Guid.NewGuid().ToByteArray();
        _repository.GetByIdAsync(vendor.Id, Arg.Any<CancellationToken>()).Returns(vendor);
        _repository.TaxIdentifierExistsAsync(Arg.Any<string>(), Arg.Any<global::Domain.Vendor.ValueObjects.VendorId?>(), Arg.Any<CancellationToken>())
            .Returns(false);

        var command = new UpdateVendorApplicationCommand(
            vendor.Id.Value, "فروشگاه تازه", vendor.LegalName, vendor.TaxIdentifier, null,
            vendor.Address, vendor.PostalCode, vendor.PhoneNumber, null, Convert.ToBase64String(rowVersion));

        var result = await UpdateHandler().Handle(command, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Name.ShouldBe("فروشگاه تازه");
        _repository.Received(1).Update(vendor, Arg.Is<byte[]?>(b => b != null && b.SequenceEqual(rowVersion)));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Update_WhenVendorRejected_ResubmitsToPending()
    {
        var ownerId = _currentUser.UserId!.Value;
        var vendor = VendorAggregate.Create(
            "فروشگاه قدیم", "شرکت قدیم", "222333444", null, "تهران", "1234567890", "02112345678", null, ownerId, Now);
        vendor.Reject(Guid.NewGuid(), "اطلاعات ناقص", Now);
        _repository.GetByIdAsync(vendor.Id, Arg.Any<CancellationToken>()).Returns(vendor);

        var result = await UpdateHandler().Handle(ValidUpdate(vendor.Id.Value), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Status.ShouldBe("Pending");
        result.Value.ReviewNote.ShouldBeNull();
    }

    [Fact]
    public async Task Update_ByVendorBOrNonMember_NeverChangesVendorA()
    {
        var ownerA = _currentUser.UserId!.Value;
        var vendorA = VendorAggregate.Create(
            "فروشنده الف", "شرکت الف", "111111", null, "تهران", "1234567890", "02112345678", null, ownerA, Now);
        _repository.GetByIdAsync(vendorA.Id, Arg.Any<CancellationToken>()).Returns(vendorA);

        var otherUser = Guid.NewGuid();
        _currentUser.UserId.Returns(otherUser);

        var nonMemberResult = await UpdateHandler().Handle(ValidUpdate(vendorA.Id.Value), CancellationToken.None);
        nonMemberResult.IsFailure.ShouldBeTrue();
        nonMemberResult.Error.Type.ShouldBe(ErrorType.NotFound);

        vendorA.AddMember(otherUser, Now);
        var memberNonOwnerResult = await UpdateHandler().Handle(ValidUpdate(vendorA.Id.Value), CancellationToken.None);
        memberNonOwnerResult.IsFailure.ShouldBeTrue();
        memberNonOwnerResult.Error.Type.ShouldBe(ErrorType.Forbidden);

        vendorA.Name.ShouldBe("فروشنده الف");
        _repository.DidNotReceive().Update(Arg.Any<VendorAggregate>(), Arg.Any<byte[]?>());
    }

    [Fact]
    public async Task Update_WithInvalidIfMatch_ReturnsValidationFailure()
    {
        var ownerId = _currentUser.UserId!.Value;
        var vendor = VendorAggregate.Create(
            "فروشنده الف", "شرکت الف", "111111", null, "تهران", "1234567890", "02112345678", null, ownerId, Now);
        _repository.GetByIdAsync(vendor.Id, Arg.Any<CancellationToken>()).Returns(vendor);

        var result = await UpdateHandler().Handle(ValidUpdate(vendor.Id.Value) with { RowVersion = "%%%not-base64%%%" }, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Type.ShouldBe(ErrorType.Validation);
    }

    [Fact]
    public async Task Update_WhenFlagOff_Fails()
    {
        _features.IsEnabledAsync(FeatureFlags.Marketplace).Returns(false);

        var result = await UpdateHandler().Handle(ValidUpdate(Guid.NewGuid()), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        await _repository.DidNotReceive().GetByIdAsync(Arg.Any<global::Domain.Vendor.ValueObjects.VendorId>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public void UpdateValidator_RejectsEmptyIdAndInvalidBase64()
    {
        var validator = new UpdateVendorApplicationValidator();
        validator.Validate(ValidUpdate(Guid.NewGuid())).IsValid.ShouldBeTrue();
        validator.Validate(ValidUpdate(Guid.Empty)).IsValid.ShouldBeFalse();
        validator.Validate(ValidUpdate(Guid.NewGuid()) with { RowVersion = "!" }).IsValid.ShouldBeFalse();
        validator.Validate(ValidUpdate(Guid.NewGuid()) with { Email = "bad" }).IsValid.ShouldBeFalse();
    }

    [Fact]
    public void SubmitCommand_UniqueConstraintMapping_IsSpecific()
    {
        var command = ValidSubmit();
        command.MapUniqueConstraintViolation("IX_Vendors_TaxIdentifier").ShouldNotBeNull();
        command.MapUniqueConstraintViolation("IX_other").ShouldBeNull();
    }

    private SubmitVendorApplicationHandler SubmitHandler() => new(
        _repository, _unitOfWork, _currentUser, _rateLimit, _audit, _features, _clock);

    private UpdateVendorApplicationHandler UpdateHandler() => new(
        _repository, _unitOfWork, _currentUser, _audit, _features, _clock);

    private static SubmitVendorApplicationCommand ValidSubmit() => new(
        "فروشگاه نمونه", "شرکت نمونه", "10101010101", "123456", "تهران، خیابان ولیعصر", "1234567890", "02188776655", "vendor@example.com");

    private static UpdateVendorApplicationCommand ValidUpdate(Guid id) => new(
        id, "فروشگاه ویرایش‌شده", "شرکت ویرایش‌شده", "10101010101", "123456", "تهران، خیابان ولیعصر", "1234567890", "02188776655", null,
        Convert.ToBase64String([9, 8, 7]));
}
