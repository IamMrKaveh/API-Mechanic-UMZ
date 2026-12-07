using Application.Common.Options;
using Application.Payment.Contracts;
using Application.Payment.Features.Shared;
using Application.Wallet.Features.Commands.InitiateWalletTopUp;
using Application.Wallet.Features.Shared;
using Domain.Order.ValueObjects;
using Domain.User.Interfaces;
using Domain.User.ValueObjects;
using Domain.Wallet.Aggregates;
using Domain.Wallet.Enums;
using Domain.Wallet.Interfaces;
using Microsoft.Extensions.Options;
using SharedKernel.Abstractions.Interfaces;
using SharedKernel.Exceptions;

namespace Tests.Application.Wallet.Features.Commands.InitiateWalletTopUp;

public sealed class InitiateWalletTopUpHandlerTests : HandlerTestBase
{
    private readonly IWalletTopUpRepository _topUpRepository = Substitute.For<IWalletTopUpRepository>();
    private readonly IUserRepository _userRepository = Substitute.For<IUserRepository>();
    private readonly IPaymentGatewayFactory _gatewayFactory = Substitute.For<IPaymentGatewayFactory>();
    private readonly IDistributedLock _distributedLock = Substitute.For<IDistributedLock>();
    private readonly IPaymentGateway _gateway = Substitute.For<IPaymentGateway>();
    private readonly IOptions<ApiBaseUrlOptions> _apiOptions = Options.Create(new ApiBaseUrlOptions { PublicBaseUrl = "https://api.example.com" });

    private readonly InitiateWalletTopUpHandler _sut;

    public InitiateWalletTopUpHandlerTests()
    {
        _gatewayFactory.GetGateway(Arg.Any<string>()).Returns(_gateway);
        _gateway.GatewayName.Returns("zarinpal");
        _distributedLock.AcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns(new FakeLockHandle("wallet:topup", true));
        _userRepository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>())
            .Returns(_ => new UserBuilder().Build());

        _sut = new InitiateWalletTopUpHandler(
            _topUpRepository, _userRepository, _gatewayFactory, CurrentUserService,
            UnitOfWork, AuditService, _distributedLock, DateTimeProvider, _apiOptions);
    }

    [Fact]
    public async Task Handle_WhenLockNotAcquired_ReturnsFailure()
    {
        CurrentUserService.UserId.Returns(Guid.NewGuid());
        _distributedLock.AcquireAsync(Arg.Any<string>(), Arg.Any<TimeSpan>(), Arg.Any<CancellationToken>())
            .Returns((ILockHandle?)null);

        var result = await _sut.Handle(new InitiateWalletTopUpCommand(50_000m, "zarinpal"), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
    }

    [Fact]
    public async Task Handle_WhenGatewaySucceeds_ReturnsSuccessWithPaymentUrl()
    {
        CurrentUserService.UserId.Returns(Guid.NewGuid());
        _gateway.InitiateAsync(
                Arg.Any<OrderId>(), Arg.Any<Money>(), Arg.Any<string>(), Arg.Any<string>(),
                Arg.Any<Email?>(), Arg.Any<PhoneNumber?>(), Arg.Any<CancellationToken>())
            .Returns(new PaymentInitiationResult("AUTH-1", "https://gateway/pay/AUTH-1", Guid.NewGuid()));

        var result = await _sut.Handle(new InitiateWalletTopUpCommand(50_000m, "zarinpal"), CancellationToken.None);

        result.ShouldBeSuccess();
        result.Value.Authority.ShouldBe("AUTH-1");
        result.Value.PaymentUrl.ShouldBe("https://gateway/pay/AUTH-1");
        result.Value.Amount.ShouldBe(50_000m);
        result.Value.Gateway.ShouldBe("zarinpal");
        await _topUpRepository.Received(1).AddAsync(Arg.Any<WalletTopUp>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenGatewayThrowsExternalServiceException_MarksFailedAndReturnsFailure()
    {
        CurrentUserService.UserId.Returns(Guid.NewGuid());
        _gateway.InitiateAsync(
                Arg.Any<OrderId>(), Arg.Any<Money>(), Arg.Any<string>(), Arg.Any<string>(),
                Arg.Any<Email?>(), Arg.Any<PhoneNumber?>(), Arg.Any<CancellationToken>())
            .Returns<Task<PaymentInitiationResult>>(_ => throw new ExternalServiceException("Zarinpal", "gateway offline"));

        var result = await _sut.Handle(new InitiateWalletTopUpCommand(50_000m, "zarinpal"), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        await AuditService.Received().LogErrorAsync(Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    private static bool IsFailedTopUp(WalletTopUp? topUp)
        => topUp is { Status: WalletTopUpStatus.Failed };

    [Fact]
    public async Task Handle_WhenSandboxGatewayIsRejected_MarksTopUpFailedWithoutCallingGateway()
    {
        CurrentUserService.UserId.Returns(Guid.NewGuid());
        _gatewayFactory.GetGateway("zarinpalsandbox")
            .Throws(new InvalidOperationException("sandbox disabled"));

        var result = await _sut.Handle(
            new InitiateWalletTopUpCommand(50_000m, "zarinpalsandbox"), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        _topUpRepository.Received(1).Update(Arg.Is<WalletTopUp>(topUp => IsFailedTopUp(topUp)));
        await _gateway.DidNotReceiveWithAnyArgs().InitiateAsync(
            default!, default!, default!, default!, default, default, default);
    }

    [Fact]
    public async Task Handle_WhenGatewayNameEmpty_UsesZarinpalAsDefault()
    {
        CurrentUserService.UserId.Returns(Guid.NewGuid());
        _gateway.InitiateAsync(
                Arg.Any<OrderId>(), Arg.Any<Money>(), Arg.Any<string>(), Arg.Any<string>(),
                Arg.Any<Email?>(), Arg.Any<PhoneNumber?>(), Arg.Any<CancellationToken>())
            .Returns(new PaymentInitiationResult("A", "u", Guid.NewGuid()));

        var result = await _sut.Handle(new InitiateWalletTopUpCommand(50_000m, ""), CancellationToken.None);

        result.ShouldBeSuccess();
        _gatewayFactory.Received().GetGateway("zarinpal");
    }

    [Fact]
    public async Task Handle_WhenOwnerIsInactive_RejectsNewTopUp()
    {
        var inactive = new UserBuilder().Build();
        inactive.Deactivate();
        _userRepository.GetByIdAsync(Arg.Any<UserId>(), Arg.Any<CancellationToken>()).Returns(inactive);
        CurrentUserService.UserId.Returns(Guid.NewGuid());

        var result = await _sut.Handle(new InitiateWalletTopUpCommand(50_000m, "zarinpal"), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Message.ShouldBe(WalletOwnerActivityPolicy.InactiveOwnerMessage);
        await _topUpRepository.DidNotReceiveWithAnyArgs().AddAsync(default!, default);
        await _gateway.DidNotReceiveWithAnyArgs().InitiateAsync(default!, default!, default!, default!, default, default, default);
    }
}
