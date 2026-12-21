using Infrastructure.Persistence;
using Application.Auth.Contracts;
using Application.Auth.Features.Commands.SendOtp;
using Application.Auth.Features.Shared;
using Application.Common.Interfaces;
using Domain.Security.Aggregates;
using Domain.Security.Enums;
using Domain.Security.Interfaces;
using Domain.Security.ValueObjects;
using Domain.User.Interfaces;
using Domain.User.ValueObjects;
using Microsoft.Extensions.Options;
using SharedKernel.Abstractions.Interfaces;
using Tests.TestInfrastructure.Assertions;
using Users = Domain.User.Aggregates.User;

namespace Tests.Application.Auth.Features.Commands.SendOtp;

public class SendOtpHandlerTests : HandlerTestBase
{
    private readonly IOtpService _otpService = Substitute.For<IOtpService>(); private readonly IOtpRepository _otpRepository = Substitute.For<IOtpRepository>(); private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>(); private readonly IInitialAdminOptions _initialAdminOptions = Substitute.For<IInitialAdminOptions>(); private readonly IPostCommitActions _postCommitActions = new PostCommitActions(); private readonly SendOtpHandler _sut;

    public SendOtpHandlerTests()
    {
        _initialAdminOptions.PhoneNumbers.Returns(new List<string>());
        SetUtcNow(2026, 8, 29, 10);
        _otpService
            .SendOtpAsync(Arg.Any<PhoneNumber>(), Arg.Any<OtpCode>(), Arg.Any<OtpPurpose>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<bool>.Success(true));
        _sut = new SendOtpHandler(UnitOfWork, _postCommitActions, _otpService, _otpRepository, _userRepository, _initialAdminOptions, DateTimeProvider, Options.Create(new AuthOptions()));
    }

    [Fact]
    public async Task Handle_WhenUserDoesNotExist_RegistersNewUserByPhone()
    {
        _userRepository
            .GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>())
            .Returns((Users?)null);
        _otpService
            .ValidateRateLimitAsync(Arg.Any<UserId>(), Arg.Any<OtpPurpose>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var command = new SendOtpCommand("09123456789", OtpPurpose.Login);

        var result = await _sut.Handle(command, CancellationToken.None);

        result.ShouldBeSuccess();
        await _userRepository.Received(1).AddAsync(
            Arg.Is<Users>(u => u!.PhoneNumber != null && u!.PhoneNumber.Value == "09123456789" && u!.IsAdmin == false),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenUserDoesNotExistAndPhoneIsInitialAdmin_PromotesNewUserToAdmin()
    {
        _initialAdminOptions.PhoneNumbers.Returns(new List<string> { "09123456789" });
        _userRepository
            .GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>())
            .Returns((Users?)null);
        _otpService
            .ValidateRateLimitAsync(Arg.Any<UserId>(), Arg.Any<OtpPurpose>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var command = new SendOtpCommand("09123456789", OtpPurpose.Login);

        var result = await _sut.Handle(command, CancellationToken.None);

        result.ShouldBeSuccess();
        await _userRepository.Received(1).AddAsync(
            Arg.Is<Users>(u => u!.IsAdmin),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenUserExists_DoesNotAddNewUser()
    {
        var existingUser = Users.RegisterByPhone(PhoneNumber.Create("09123456789"));
        _userRepository
            .GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>())
            .Returns(existingUser);
        _otpService
            .ValidateRateLimitAsync(Arg.Any<UserId>(), Arg.Any<OtpPurpose>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var command = new SendOtpCommand("09123456789", OtpPurpose.Login);

        var result = await _sut.Handle(command, CancellationToken.None);

        result.ShouldBeSuccess();
        await _userRepository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
    }

    [Fact]
    public async Task Handle_WhenRateLimitExceeded_ReturnsFailureAndDoesNotAddOtp()
    {
        var existingUser = Users.RegisterByPhone(PhoneNumber.Create("09123456789"));
        _userRepository
            .GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>())
            .Returns(existingUser);
        _otpService
            .ValidateRateLimitAsync(Arg.Any<UserId>(), Arg.Any<OtpPurpose>(), Arg.Any<CancellationToken>())
            .Returns(false);

        var command = new SendOtpCommand("09123456789", OtpPurpose.Login);

        var result = await _sut.Handle(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        await _otpRepository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        await UnitOfWork.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    [Fact]
    public async Task Handle_WhenRateLimitPasses_AddsOtpAndSavesChanges()
    {
        var existingUser = Users.RegisterByPhone(PhoneNumber.Create("09123456789"));
        _userRepository
            .GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>())
            .Returns(existingUser);
        _otpService
            .ValidateRateLimitAsync(Arg.Any<UserId>(), Arg.Any<OtpPurpose>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var command = new SendOtpCommand("09123456789", OtpPurpose.Login);

        var result = await _sut.Handle(command, CancellationToken.None);

        result.ShouldBeSuccess();
        await _otpRepository.Received(1).AddAsync(
            Arg.Is<UserOtp>(o => o!.UserId == existingUser.Id && o!.Purpose == OtpPurpose.Login),
            Arg.Any<CancellationToken>());
        await UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenRateLimitPasses_DoesNotSendOtpSmsBeforeCommit()
    {
        var existingUser = Users.RegisterByPhone(PhoneNumber.Create("09123456789"));
        _userRepository
            .GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>())
            .Returns(existingUser);
        _otpService
            .ValidateRateLimitAsync(Arg.Any<UserId>(), Arg.Any<OtpPurpose>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var command = new SendOtpCommand("09123456789", OtpPurpose.Login);

        var result = await _sut.Handle(command, CancellationToken.None);

        result.ShouldBeSuccess();
        _postCommitActions.Count.ShouldBe(1);
        await _otpService.DidNotReceiveWithAnyArgs().SendOtpAsync(default!, default!, default, default);
    }

    [Fact]
    public async Task Handle_WhenRateLimitPasses_SendsOtpSmsExactlyOnceAfterCommit()
    {
        var existingUser = Users.RegisterByPhone(PhoneNumber.Create("09123456789"));
        _userRepository
            .GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>())
            .Returns(existingUser);
        _otpService
            .ValidateRateLimitAsync(Arg.Any<UserId>(), Arg.Any<OtpPurpose>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var command = new SendOtpCommand("09123456789", OtpPurpose.Login);

        var result = await _sut.Handle(command, CancellationToken.None);
        result.ShouldBeSuccess();

        var drained = await _postCommitActions.DrainAsync(0);

        drained.Count.ShouldBe(1);
        drained[0].IsSuccess.ShouldBeTrue();
        _postCommitActions.Count.ShouldBe(0);
        await _otpService.Received(1).SendOtpAsync(
            Arg.Is<PhoneNumber>(p => p!.Value == "09123456789"),
            Arg.Any<OtpCode>(),
            OtpPurpose.Login,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenRateLimitExceeded_EnqueuesNothingAndSendsNoSms()
    {
        var existingUser = Users.RegisterByPhone(PhoneNumber.Create("09123456789"));
        _userRepository
            .GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>())
            .Returns(existingUser);
        _otpService
            .ValidateRateLimitAsync(Arg.Any<UserId>(), Arg.Any<OtpPurpose>(), Arg.Any<CancellationToken>())
            .Returns(false);

        var command = new SendOtpCommand("09123456789", OtpPurpose.Login);

        var result = await _sut.Handle(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        _postCommitActions.Count.ShouldBe(0);
        await _otpService.DidNotReceiveWithAnyArgs().SendOtpAsync(default!, default!, default, default);
    }

    [Fact]
    public async Task Handle_WhenRateLimitPasses_UsesOtpExpirationFromAuthOptions()
    {
        // SEC-21: OTP lifetime must come from the Auth section, not a hardcoded value.
        var authOptions = new AuthOptions { OtpExpirationMinutes = 10 };
        var sut = new SendOtpHandler(
            UnitOfWork, _postCommitActions, _otpService, _otpRepository, _userRepository, _initialAdminOptions, DateTimeProvider,
            Options.Create(authOptions));
        var existingUser = Users.RegisterByPhone(PhoneNumber.Create("09123456789"));
        _userRepository
            .GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>())
            .Returns(existingUser);
        _otpService
            .ValidateRateLimitAsync(Arg.Any<UserId>(), Arg.Any<OtpPurpose>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var result = await sut.Handle(new SendOtpCommand("09123456789", OtpPurpose.Login), CancellationToken.None);

        result.ShouldBeSuccess();
        await _otpRepository.Received(1).AddAsync(
            Arg.Is<UserOtp>(o => o!.ExpiresAt == DateTimeProvider.UtcNow.AddMinutes(10)),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenTestOtpCodeConfigured_UsesFixedCodeInsteadOfRandom()
    {
        var authOptions = new AuthOptions { TestOtpCode = "123456" };
        var sut = new SendOtpHandler(
            UnitOfWork, _postCommitActions, _otpService, _otpRepository, _userRepository, _initialAdminOptions, DateTimeProvider,
            Options.Create(authOptions));
        var existingUser = Users.RegisterByPhone(PhoneNumber.Create("09123456789"));
        _userRepository
            .GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>())
            .Returns(existingUser);
        _otpService
            .ValidateRateLimitAsync(Arg.Any<UserId>(), Arg.Any<OtpPurpose>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var result = await sut.Handle(new SendOtpCommand("09123456789", OtpPurpose.Login), CancellationToken.None);

        result.ShouldBeSuccess();
        await _postCommitActions.DrainAsync(0);
        await _otpService.Received(1).SendOtpAsync(
            Arg.Any<PhoneNumber>(),
            Arg.Is<OtpCode>(c => c!.Value == "123456"),
            OtpPurpose.Login,
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenSendOtpFails_PersistsOtpAndSurfacesFailureOnlyAfterCommit()
    {
        var existingUser = Users.RegisterByPhone(PhoneNumber.Create("09123456789"));
        _userRepository
            .GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>())
            .Returns(existingUser);
        _otpService
            .ValidateRateLimitAsync(Arg.Any<UserId>(), Arg.Any<OtpPurpose>(), Arg.Any<CancellationToken>())
            .Returns(true);
        _otpService
            .SendOtpAsync(Arg.Any<PhoneNumber>(), Arg.Any<OtpCode>(), Arg.Any<OtpPurpose>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<bool>.Failure("ارسال کد تأیید ناموفق بود."));

        var command = new SendOtpCommand("09123456789", OtpPurpose.Login);

        var result = await _sut.Handle(command, CancellationToken.None);

        result.ShouldBeSuccess();
        await UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());

        var drained = await _postCommitActions.DrainAsync(0);

        drained.Count.ShouldBe(1);
        drained[0].IsFailure.ShouldBeTrue();
        drained[0].Error.Message.ShouldBe("ارسال کد تأیید ناموفق بود.");
    }
}

