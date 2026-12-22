using System.Text;
using System.Text.Json;
using Application.Auth.Contracts;
using Application.Auth.Features.Commands.VerifyOtp;
using Application.Auth.Features.Shared;
using Application.Passkey.Contracts;
using Application.Passkey.Features.Commands.BeginPasskeyLogin;
using Application.Passkey.Features.Commands.BeginPasskeyRegistration;
using Application.Passkey.Features.Commands.CompletePasskeyLogin;
using Application.Passkey.Features.Commands.CompletePasskeyRegistration;
using Application.Passkey.Features.Commands.DeletePasskey;
using Application.Passkey.Features.Queries.ListPasskeys;
using Application.Passkey.Features.Shared;
using Application.Passkey.Options;
using Application.Passkey.Services;
using Application.Security.Contracts;
using Domain.Security.Aggregates;
using Domain.Security.Enums;
using Domain.Security.Interfaces;
using Domain.Security.ValueObjects;
using Domain.User.Interfaces;
using Domain.User.ValueObjects;
using Infrastructure.Cache.Services;
using Infrastructure.Passkey.Services;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Exceptions;
using SharedKernel.Results;
using SharedKernel.ValueObjects;
using Tests.TestInfrastructure.Builders;
using RefreshTokens = Domain.Security.ValueObjects.RefreshToken;
using UserEntity = Domain.User.Aggregates.User;

namespace Tests.Application.Passkey;

public class PasskeyTests : HandlerTestBase
{
    private readonly IAdminPasskeyCredentialRepository _credentials =
        Substitute.For<IAdminPasskeyCredentialRepository>();
    private readonly IUserRepository _users = Substitute.For<IUserRepository>();
    private readonly IPasskeyChallengeStore _challengeStore = Substitute.For<IPasskeyChallengeStore>();
    private readonly IPasskeyService _passkeyService = Substitute.For<IPasskeyService>();
    private readonly IRateLimitService _rateLimit = Substitute.For<IRateLimitService>();
    private readonly ISessionService _sessionService = Substitute.For<ISessionService>();
    private readonly IJwtTokenGenerator _jwtTokenGenerator = Substitute.For<IJwtTokenGenerator>();
    private readonly IFeatureManager _features = Substitute.For<IFeatureManager>();

    private static DateTime Now => new(2026, 12, 22, 10, 0, 0, DateTimeKind.Utc);

    private static readonly IOptions<PasskeyOptions> PasskeyConfig = Options.Create(new PasskeyOptions
    {
        RpId = "localhost",
        RpName = "Ledka",
        AllowedOrigins = ["http://localhost:4200"],
        ChallengeTtlMinutes = 5,
        ReauthWindowMinutes = 5,
        LoginRateLimitAttempts = 20,
        LoginRateLimitWindowMinutes = 5
    });

    private static readonly IOptions<JwtOptions> JwtConfig = Options.Create(new JwtOptions
    {
        Key = "test-signing-key-with-at-least-32-characters-length",
        Issuer = "mechanic-tests-issuer",
        Audience = "mechanic-tests-audience",
        AccessTokenExpirationMinutes = 60,
        RefreshTokenExpirationDays = 30
    });

    public PasskeyTests()
    {
        _features.IsEnabledAsync(FeatureFlags.AdminPasskey).Returns(true);
        _rateLimit.IsLimitedAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<int>())
            .Returns(Task.FromResult((false, (TimeSpan?)null)));
        SetUtcNow(2026, 12, 22, 10, 0, 0);
    }

    private static UserEntity CreateAdmin()
    {
        var user = new UserBuilder().WithPhoneNumber(PhoneNumber.Create("09121111111")).Build();
        user.PromoteToAdmin();
        return user;
    }

    private static AdminPasskeyCredential CreateCredential(
        UserId userId,
        string credentialId = "cred-1",
        uint signCount = 5)
        => AdminPasskeyCredential.Create(
            userId,
            credentialId,
            [1, 2, 3],
            signCount,
            Guid.NewGuid(),
            "Laptop",
            Now);

    private static PasskeyAssertionResponseDto AssertionResponse(string credentialId = "cred-1") => new(
        credentialId,
        credentialId,
        "public-key",
        "client-data",
        "authenticator-data",
        "signature",
        PasskeyEncoding.EncodeUserId(Guid.NewGuid()));

    [Fact]
    public void Credential_Create_NormalizesNameAndStartsUnused()
    {
        var credential = AdminPasskeyCredential.Create(
            UserId.NewId(), "cred-1", [1, 2, 3], 0, Guid.NewGuid(), "  ", Now);

        credential.Name.ShouldBe("کلید دسترسی");
        credential.LastUsedAt.ShouldBeNull();
        credential.SignCount.ShouldBe(0u);
    }

    [Fact]
    public void Credential_RecordSuccessfulAssertion_WhenCounterDecreases_Throws()
    {
        var credential = CreateCredential(UserId.NewId(), signCount: 5);

        Should.Throw<DomainException>(() =>
            credential.RecordSuccessfulAssertion(4, Now));
        credential.RecordSuccessfulAssertion(5, Now);
        credential.LastUsedAt.ShouldNotBeNull();
    }

    [Fact]
    public void PasskeyEncoding_RoundTripsBase64Url()
    {
        var bytes = new byte[] { 0, 255, 16, 32, 64, 128 };

        var encoded = PasskeyEncoding.Encode(bytes);

        encoded.Contains('+').ShouldBeFalse();
        encoded.Contains('/').ShouldBeFalse();
        encoded.Contains('=').ShouldBeFalse();
        PasskeyEncoding.Decode(encoded).ShouldBe(bytes);
    }

    [Fact]
    public async Task ChallengeStore_ConsumeIsOneTime()
    {
        var cache = new InMemoryCacheService(new MemoryCache(new MemoryCacheOptions()));
        var store = new PasskeyChallengeStore(cache);

        await store.StoreAsync("passkey:test", "payload", TimeSpan.FromMinutes(5));

        (await store.ConsumeAsync("passkey:test")).ShouldBe("payload");
        (await store.ConsumeAsync("passkey:test")).ShouldBeNull();
    }

    [Fact]
    public async Task BeginRegistration_WhenFlagDisabled_ReturnsNotFound()
    {
        _features.IsEnabledAsync(FeatureFlags.AdminPasskey).Returns(false);
        var handler = new BeginPasskeyRegistrationHandler(
            _credentials, _users, _challengeStore, _passkeyService, CurrentUserService,
            _features, PasskeyConfig, DateTimeProvider);

        var result = await handler.Handle(new BeginPasskeyRegistrationCommand(), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Type.ShouldBe(ErrorType.NotFound);
    }

    [Fact]
    public async Task BeginRegistration_WhenNonAdmin_ReturnsForbidden()
    {
        AuthenticateAs(isAdmin: false);
        var handler = new BeginPasskeyRegistrationHandler(
            _credentials, _users, _challengeStore, _passkeyService, CurrentUserService,
            _features, PasskeyConfig, DateTimeProvider);

        var result = await handler.Handle(new BeginPasskeyRegistrationCommand(), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Type.ShouldBe(ErrorType.Forbidden);
    }

    [Fact]
    public async Task BeginRegistration_WhenAuthenticationIsStale_ReturnsForbidden()
    {
        var admin = CreateAdmin();
        AuthenticateAs(admin.Id.Value, isAdmin: true);
        CurrentUserService.AuthenticatedAt.Returns(Now.AddMinutes(-10));
        var handler = new BeginPasskeyRegistrationHandler(
            _credentials, _users, _challengeStore, _passkeyService, CurrentUserService,
            _features, PasskeyConfig, DateTimeProvider);

        var result = await handler.Handle(new BeginPasskeyRegistrationCommand(), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Type.ShouldBe(ErrorType.Forbidden);
    }

    [Fact]
    public async Task BeginRegistration_WhenValid_StoresChallengeAndExcludesExisting()
    {
        var admin = CreateAdmin();
        AuthenticateAs(admin.Id.Value, isAdmin: true);
        CurrentUserService.AuthenticatedAt.Returns(Now.AddMinutes(-1));
        _users.GetByIdAsync(admin.Id, Arg.Any<CancellationToken>()).Returns(admin);
        _credentials.ListByUserIdAsync(admin.Id, Arg.Any<CancellationToken>())
            .Returns([CreateCredential(admin.Id)]);
        var dto = new PasskeyRegistrationOptionsDto(
            "flow", "challenge", new PasskeyRpDto("localhost", "Ledka"),
            new PasskeyUserDto("uid", "user", "User"), [], 60000, "none", [],
            new PasskeyAuthenticatorSelectionDto(null, "preferred", "preferred"));
        _passkeyService.CreateRegistrationOptions(
                Arg.Any<string>(), admin.Id.Value, Arg.Any<string>(), Arg.Any<string>(),
                Arg.Any<IReadOnlyList<PasskeyCredentialDescriptorDto>>())
            .Returns(new PasskeyRegistrationOptionsResult(dto, "serialized-options"));

        var handler = new BeginPasskeyRegistrationHandler(
            _credentials, _users, _challengeStore, _passkeyService, CurrentUserService,
            _features, PasskeyConfig, DateTimeProvider);
        var result = await handler.Handle(new BeginPasskeyRegistrationCommand(), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        _passkeyService.Received(1).CreateRegistrationOptions(
            Arg.Any<string>(),
            admin.Id.Value,
            Arg.Any<string>(),
            Arg.Any<string>(),
            Arg.Is<IReadOnlyList<PasskeyCredentialDescriptorDto>>(list =>
                list != null && list.Count == 1 && list.First().Id == "cred-1"));
        await _challengeStore.Received(1).StoreAsync(
            Arg.Is<string>(key => key != null && key.StartsWith("passkey:register:", StringComparison.Ordinal)),
            "serialized-options",
            TimeSpan.FromMinutes(5),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CompleteRegistration_WhenChallengeIsMissing_FailsWithoutVerifying()
    {
        var admin = CreateAdmin();
        AuthenticateAs(admin.Id.Value, isAdmin: true);
        CurrentUserService.AuthenticatedAt.Returns(Now);
        _challengeStore.ConsumeAsync("passkey:register:flow", Arg.Any<CancellationToken>())
            .Returns((string?)null);

        var handler = new CompletePasskeyRegistrationHandler(
            _credentials, _challengeStore, _passkeyService, CurrentUserService, UnitOfWork,
            _features, PasskeyConfig, DateTimeProvider);
        var result = await handler.Handle(
            new CompletePasskeyRegistrationCommand(
                "flow", "Laptop",
                new PasskeyRegistrationResponseDto("cred-1", "cred-1", "public-key", "cd", "ao")),
            CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        await _passkeyService.DidNotReceive().VerifyRegistrationAsync(
            Arg.Any<string>(), Arg.Any<PasskeyRegistrationResponseDto>(),
            Arg.Any<Func<string, Task<bool>>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CompleteRegistration_WhenVerificationFails_DoesNotAddCredential()
    {
        var admin = CreateAdmin();
        AuthenticateAs(admin.Id.Value, isAdmin: true);
        CurrentUserService.AuthenticatedAt.Returns(Now);
        _challengeStore.ConsumeAsync("passkey:register:flow", Arg.Any<CancellationToken>())
            .Returns("options-json");
        _passkeyService.VerifyRegistrationAsync(
                Arg.Any<string>(), Arg.Any<PasskeyRegistrationResponseDto>(),
                Arg.Any<Func<string, Task<bool>>>(), Arg.Any<CancellationToken>())
            .Returns(new PasskeyRegistrationVerificationResult(false, string.Empty, [], 0, Guid.Empty));

        var handler = new CompletePasskeyRegistrationHandler(
            _credentials, _challengeStore, _passkeyService, CurrentUserService, UnitOfWork,
            _features, PasskeyConfig, DateTimeProvider);
        var result = await handler.Handle(
            new CompletePasskeyRegistrationCommand(
                "flow", "Laptop",
                new PasskeyRegistrationResponseDto("cred-1", "cred-1", "public-key", "cd", "ao")),
            CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        await _credentials.DidNotReceive().AddAsync(Arg.Any<AdminPasskeyCredential>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CompleteRegistration_WhenValid_CreatesCredential()
    {
        var admin = CreateAdmin();
        AuthenticateAs(admin.Id.Value, isAdmin: true);
        CurrentUserService.AuthenticatedAt.Returns(Now);
        _challengeStore.ConsumeAsync("passkey:register:flow", Arg.Any<CancellationToken>())
            .Returns("options-json");
        var aaGuid = Guid.NewGuid();
        _passkeyService.VerifyRegistrationAsync(
                Arg.Any<string>(), Arg.Any<PasskeyRegistrationResponseDto>(),
                Arg.Any<Func<string, Task<bool>>>(), Arg.Any<CancellationToken>())
            .Returns(new PasskeyRegistrationVerificationResult(true, "cred-1", [1, 2, 3], 0, aaGuid));

        var handler = new CompletePasskeyRegistrationHandler(
            _credentials, _challengeStore, _passkeyService, CurrentUserService, UnitOfWork,
            _features, PasskeyConfig, DateTimeProvider);
        var result = await handler.Handle(
            new CompletePasskeyRegistrationCommand(
                "flow", "Laptop",
                new PasskeyRegistrationResponseDto("cred-1", "cred-1", "public-key", "cd", "ao")),
            CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Name.ShouldBe("Laptop");
        await _credentials.Received(1).AddAsync(
            Arg.Is<AdminPasskeyCredential>(c =>
                c != null && c.UserId == admin.Id && c.CredentialId == "cred-1" && c.AaGuid == aaGuid),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task BeginLogin_WhenRateLimited_ReturnsRateLimitFailure()
    {
        CurrentUserService.IpAddress.Returns("127.0.0.1");
        _rateLimit.IsLimitedAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<int>())
            .Returns(Task.FromResult((true, (TimeSpan?)TimeSpan.FromMinutes(5))));
        var handler = new BeginPasskeyLoginHandler(
            _challengeStore, _passkeyService, _rateLimit, CurrentUserService, _features, PasskeyConfig);

        var result = await handler.Handle(new BeginPasskeyLoginCommand(), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Type.ShouldBe(ErrorType.RateLimitExceeded);
        await _challengeStore.DidNotReceive().StoreAsync(
            Arg.Any<string>(), Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task BeginLogin_WhenValid_StoresOneTimeChallenge()
    {
        CurrentUserService.IpAddress.Returns("127.0.0.1");
        var dto = new PasskeyLoginOptionsDto(
            "flow", "challenge", "localhost", 60000, "preferred", []);
        _passkeyService.CreateAssertionOptions(Arg.Any<string>(), Arg.Any<IReadOnlyList<PasskeyCredentialDescriptorDto>>())
            .Returns(new PasskeyLoginOptionsResult(dto, "assertion-options"));
        var handler = new BeginPasskeyLoginHandler(
            _challengeStore, _passkeyService, _rateLimit, CurrentUserService, _features, PasskeyConfig);

        var result = await handler.Handle(new BeginPasskeyLoginCommand(), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.RpId.ShouldBe("localhost");
        await _challengeStore.Received(1).StoreAsync(
            Arg.Is<string>(key => key != null && key.StartsWith("passkey:login:", StringComparison.Ordinal)),
            "assertion-options",
            TimeSpan.FromMinutes(5),
            Arg.Any<CancellationToken>());
    }

    private CompletePasskeyLoginHandler CreateLoginHandler() => new(
        _credentials, _challengeStore, _passkeyService, _users, _sessionService,
        _jwtTokenGenerator, _rateLimit, CurrentUserService, AuditService, UnitOfWork,
        _features, PasskeyConfig, JwtConfig, DateTimeProvider);

    [Fact]
    public async Task CompleteLogin_WhenChallengeAlreadyConsumed_Fails()
    {
        CurrentUserService.IpAddress.Returns("127.0.0.1");
        _challengeStore.ConsumeAsync("passkey:login:flow", Arg.Any<CancellationToken>())
            .Returns((string?)null);

        var result = await CreateLoginHandler().Handle(
            new CompletePasskeyLoginCommand("flow", AssertionResponse()),
            CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        await _credentials.DidNotReceive().GetByCredentialIdAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CompleteLogin_WhenCredentialUnknown_Fails()
    {
        CurrentUserService.IpAddress.Returns("127.0.0.1");
        _challengeStore.ConsumeAsync("passkey:login:flow", Arg.Any<CancellationToken>())
            .Returns("options-json");
        _credentials.GetByCredentialIdAsync("cred-1", Arg.Any<CancellationToken>())
            .Returns((AdminPasskeyCredential?)null);

        var result = await CreateLoginHandler().Handle(
            new CompletePasskeyLoginCommand("flow", AssertionResponse()),
            CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        await _sessionService.DidNotReceive().CreateSessionAsync(
            Arg.Any<UserId>(), Arg.Any<IpAddress>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CompleteLogin_WhenSignCountDecreased_LogsSecurityEventAndFails()
    {
        CurrentUserService.IpAddress.Returns("127.0.0.1");
        var admin = CreateAdmin();
        var credential = CreateCredential(admin.Id);
        _challengeStore.ConsumeAsync("passkey:login:flow", Arg.Any<CancellationToken>())
            .Returns("options-json");
        _credentials.GetByCredentialIdAsync("cred-1", Arg.Any<CancellationToken>()).Returns(credential);
        _users.GetByIdAsync(admin.Id, Arg.Any<CancellationToken>()).Returns(admin);
        _passkeyService.VerifyAssertionAsync(
                Arg.Any<string>(), Arg.Any<PasskeyAssertionResponseDto>(),
                Arg.Any<byte[]>(), Arg.Any<uint>(), admin.Id.Value, Arg.Any<CancellationToken>())
            .Returns(new PasskeyAssertionVerificationResult(false, 0, true));

        var result = await CreateLoginHandler().Handle(
            new CompletePasskeyLoginCommand("flow", AssertionResponse()),
            CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        await AuditService.Received(1).LogSecurityEventAsync(
            "PasskeySignCountDecreased",
            Arg.Any<string>(),
            Arg.Any<IpAddress>(),
            admin.Id,
            Arg.Any<CancellationToken>());
        credential.SignCount.ShouldBe(5u);
    }

    [Fact]
    public async Task CompleteLogin_WhenValid_UpdatesCredentialAndReturnsTokens()
    {
        CurrentUserService.IpAddress.Returns("127.0.0.1");
        CurrentUserService.UserAgent.Returns("TestAgent");
        var admin = CreateAdmin();
        var credential = CreateCredential(admin.Id, signCount: 5);
        _challengeStore.ConsumeAsync("passkey:login:flow", Arg.Any<CancellationToken>())
            .Returns("options-json");
        _credentials.GetByCredentialIdAsync("cred-1", Arg.Any<CancellationToken>()).Returns(credential);
        _users.GetByIdAsync(admin.Id, Arg.Any<CancellationToken>()).Returns(admin);
        _passkeyService.VerifyAssertionAsync(
                Arg.Any<string>(), Arg.Any<PasskeyAssertionResponseDto>(),
                Arg.Any<byte[]>(), Arg.Any<uint>(), admin.Id.Value, Arg.Any<CancellationToken>())
            .Returns(new PasskeyAssertionVerificationResult(true, 6, false));
        _sessionService.CreateSessionAsync(
                admin.Id, Arg.Any<IpAddress>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<RefreshTokenResult>.Success(new RefreshTokenResult(
                Guid.NewGuid(), RefreshTokens.Generate().Value, Now.AddDays(30), admin.Id.Value)));
        _jwtTokenGenerator.GenerateAccessToken(admin, Arg.Any<SessionId>()).Returns("access-token");

        var result = await CreateLoginHandler().Handle(
            new CompletePasskeyLoginCommand("flow", AssertionResponse()),
            CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.AccessToken.ShouldBe("access-token");
        result.Value.User.IsAdmin.ShouldBeTrue();
        credential.SignCount.ShouldBe(6u);
        credential.LastUsedAt.ShouldNotBeNull();
        _credentials.Received(1).Update(credential);
        _users.Received(1).Update(admin);
    }

    [Fact]
    public async Task ListPasskeys_WhenNonAdmin_ReturnsForbidden()
    {
        AuthenticateAs(isAdmin: false);
        var handler = new ListPasskeysHandler(_credentials, CurrentUserService, _features);

        var result = await handler.Handle(new ListPasskeysQuery(), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Type.ShouldBe(ErrorType.Forbidden);
    }

    [Fact]
    public async Task ListPasskeys_ReturnsCurrentUserCredentials()
    {
        var admin = CreateAdmin();
        AuthenticateAs(admin.Id.Value, isAdmin: true);
        _credentials.ListByUserIdAsync(admin.Id, Arg.Any<CancellationToken>())
            .Returns([CreateCredential(admin.Id)]);
        var handler = new ListPasskeysHandler(_credentials, CurrentUserService, _features);

        var result = await handler.Handle(new ListPasskeysQuery(), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.Count.ShouldBe(1);
        result.Value[0].Name.ShouldBe("Laptop");
    }

    [Fact]
    public async Task DeletePasskey_WhenLastPasskeyAndRequiredFlagOn_Fails()
    {
        var admin = CreateAdmin();
        AuthenticateAs(admin.Id.Value, isAdmin: true);
        var credential = CreateCredential(admin.Id);
        _credentials.GetByIdAsync(credential.Id, Arg.Any<CancellationToken>()).Returns(credential);
        _credentials.CountByUserIdAsync(admin.Id, Arg.Any<CancellationToken>()).Returns(1);
        _features.IsEnabledAsync(FeatureFlags.AdminPasskeyRequired).Returns(true);
        var handler = new DeletePasskeyHandler(_credentials, UnitOfWork, CurrentUserService, _features);

        var result = await handler.Handle(new DeletePasskeyCommand(credential.Id.Value), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        _credentials.DidNotReceive().Remove(Arg.Any<AdminPasskeyCredential>());
    }

    [Fact]
    public async Task DeletePasskey_WhenValid_RemovesCredential()
    {
        var admin = CreateAdmin();
        AuthenticateAs(admin.Id.Value, isAdmin: true);
        var credential = CreateCredential(admin.Id);
        _credentials.GetByIdAsync(credential.Id, Arg.Any<CancellationToken>()).Returns(credential);
        _features.IsEnabledAsync(FeatureFlags.AdminPasskeyRequired).Returns(false);
        var handler = new DeletePasskeyHandler(_credentials, UnitOfWork, CurrentUserService, _features);

        var result = await handler.Handle(new DeletePasskeyCommand(credential.Id.Value), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        _credentials.Received(1).Remove(credential);
    }

    [Fact]
    public async Task VerifyOtp_WhenAdminPasskeyRequiredAndHasPasskey_ReturnsForbidden()
    {
        var phone = PhoneNumber.Create("09123456789");
        var admin = new UserBuilder().WithPhoneNumber(phone).Build();
        admin.PromoteToAdmin();
        var otp = new UserOtpBuilder()
            .WithUserId(admin.Id)
            .WithCode("135790")
            .WithPurpose(OtpPurpose.Login)
            .Build(Now);
        _users.GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>()).Returns(admin);
        var otpRepository = Substitute.For<IOtpRepository>();
        otpRepository.GetLatestActiveByUserIdAsync(admin.Id, Arg.Any<OtpPurpose>(), Arg.Any<CancellationToken>())
            .Returns(otp);
        _features.IsEnabledAsync(FeatureFlags.AdminPasskeyRequired).Returns(true);
        _credentials.CountByUserIdAsync(admin.Id, Arg.Any<CancellationToken>()).Returns(1);
        var handler = new VerifyOtpHandler(
            otpRepository, _users, _sessionService, _jwtTokenGenerator, CurrentUserService,
            DateTimeProvider, JwtConfig, Options.Create(new AuthOptions()),
            _credentials, _features);

        var result = await handler.Handle(new VerifyOtpCommand("09123456789", "135790"), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Type.ShouldBe(ErrorType.Forbidden);
        await _sessionService.DidNotReceive().CreateSessionAsync(
            Arg.Any<UserId>(), Arg.Any<IpAddress>(), Arg.Any<string?>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task VerifyOtp_WhenAdminPasskeyRequiredAndNoPasskey_AllowsLogin()
    {
        var phone = PhoneNumber.Create("09123456789");
        var admin = new UserBuilder().WithPhoneNumber(phone).Build();
        admin.PromoteToAdmin();
        var otp = new UserOtpBuilder()
            .WithUserId(admin.Id)
            .WithCode("135790")
            .WithPurpose(OtpPurpose.Login)
            .Build(Now);
        _users.GetByPhoneNumberAsync(Arg.Any<PhoneNumber>(), Arg.Any<CancellationToken>()).Returns(admin);
        var otpRepository = Substitute.For<IOtpRepository>();
        otpRepository.GetLatestActiveByUserIdAsync(admin.Id, Arg.Any<OtpPurpose>(), Arg.Any<CancellationToken>())
            .Returns(otp);
        _features.IsEnabledAsync(FeatureFlags.AdminPasskeyRequired).Returns(true);
        _credentials.CountByUserIdAsync(admin.Id, Arg.Any<CancellationToken>()).Returns(0);
        _sessionService.CreateSessionAsync(
                admin.Id, Arg.Any<IpAddress>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<RefreshTokenResult>.Success(new RefreshTokenResult(
                Guid.NewGuid(), RefreshTokens.Generate().Value, Now.AddDays(30), admin.Id.Value)));
        _jwtTokenGenerator.GenerateAccessToken(admin, Arg.Any<SessionId>()).Returns("access-token");
        var handler = new VerifyOtpHandler(
            otpRepository, _users, _sessionService, _jwtTokenGenerator, CurrentUserService,
            DateTimeProvider, JwtConfig, Options.Create(new AuthOptions()),
            _credentials, _features);

        var result = await handler.Handle(new VerifyOtpCommand("09123456789", "135790"), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.AccessToken.ShouldBe("access-token");
    }

    [Fact]
    public async Task Fido2Service_AssertionWithInvalidOrigin_IsRejected()
    {
        var service = new Fido2PasskeyService(
            PasskeyConfig,
            Substitute.For<ILogger<Fido2PasskeyService>>());
        var options = service.CreateAssertionOptions("flow", []);
        var userId = Guid.NewGuid();
        var credentialId = new byte[] { 10, 20, 30 };
        var clientData = JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["type"] = "webauthn.get",
            ["challenge"] = options.Options.Challenge,
            ["origin"] = "https://evil.example"
        });
        var authenticatorData = new byte[37];
        authenticatorData[32] = 0x01;

        var response = new PasskeyAssertionResponseDto(
            PasskeyEncoding.Encode(credentialId),
            PasskeyEncoding.Encode(credentialId),
            "public-key",
            PasskeyEncoding.Encode(Encoding.UTF8.GetBytes(clientData)),
            PasskeyEncoding.Encode(authenticatorData),
            PasskeyEncoding.Encode([9, 9, 9]),
            PasskeyEncoding.EncodeUserId(userId));

        var result = await service.VerifyAssertionAsync(
            options.SerializedOptions, response, [1, 2, 3], 0, userId);

        result.Success.ShouldBeFalse();
        result.SignCountDecreased.ShouldBeFalse();
    }

    [Fact]
    public void Fido2Service_RegistrationOptions_UseConfiguredRpId()
    {
        var service = new Fido2PasskeyService(
            PasskeyConfig,
            Substitute.For<ILogger<Fido2PasskeyService>>());

        var result = service.CreateRegistrationOptions(
            "flow", Guid.NewGuid(), "user", "User", []);

        result.Options.Rp.Id.ShouldBe("localhost");
        result.Options.PubKeyCredParams.ShouldNotBeEmpty();
        result.SerializedOptions.ShouldNotBeNullOrWhiteSpace();
    }
}
