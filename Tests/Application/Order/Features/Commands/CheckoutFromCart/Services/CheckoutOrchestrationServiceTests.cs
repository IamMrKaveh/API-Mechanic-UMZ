using Application.Campaign.Contracts;
using Application.Loyalty.Contracts;
using Application.Risk.Services;
using Application.Loyalty.Features.Shared;
using Application.Order.Features.Commands.CheckoutFromCart;
using Application.Order.Features.Commands.CheckoutFromCart.Interfaces;
using Application.Order.Features.Shared;
using Application.Inventory.Contracts;
using Domain.Cart.Aggregates;
using Domain.Cart.Interfaces;
using Domain.Cart.ValueObjects;
using Domain.Order.Interfaces;
using Domain.Order.ValueObjects;
using Domain.Payment.Aggregates;
using Domain.Payment.Interfaces;
using Domain.Payment.ValueObjects;
using Domain.User.ValueObjects;
using Application.Order.Features.Commands.CheckoutFromCart.Services;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;
using SharedKernel.Results;
using SharedKernel.ValueObjects;
using Tests.TestInfrastructure.Assertions;

namespace Tests.Application.Order.Features.Commands.CheckoutFromCart.Services;

public class CheckoutOrchestrationServiceTests : HandlerTestBase
{
    private readonly ICheckoutAddressResolverService _addressResolver = Substitute.For<ICheckoutAddressResolverService>();
    private readonly ICheckoutCartItemBuilderService _cartItemBuilder = Substitute.For<ICheckoutCartItemBuilderService>();
    private readonly ICheckoutShippingValidatorService _shippingValidator = Substitute.For<ICheckoutShippingValidatorService>();
    private readonly ICheckoutDiscountApplicatorService _discountApplicator = Substitute.For<ICheckoutDiscountApplicatorService>();
    private readonly ICheckoutStockValidatorService _stockValidator = Substitute.For<ICheckoutStockValidatorService>();
    private readonly ICheckoutPriceValidatorService _priceValidator = Substitute.For<ICheckoutPriceValidatorService>();
    private readonly ICheckoutOrderCreationService _orderCreation = Substitute.For<ICheckoutOrderCreationService>();
    private readonly ICheckoutPaymentStrategyResolver _strategyResolver = Substitute.For<ICheckoutPaymentStrategyResolver>();
    private readonly IInventoryService _inventoryService = Substitute.For<IInventoryService>();
    private readonly ICartRepository _cartRepository = Substitute.For<ICartRepository>();
    private readonly IOrderRepository _orderRepository = Substitute.For<IOrderRepository>();
    private readonly IPaymentTransactionRepository _paymentTransactionRepository = Substitute.For<IPaymentTransactionRepository>();
    private readonly ICheckoutPaymentStrategy _strategy = Substitute.For<ICheckoutPaymentStrategy>();
    private readonly ICampaignQuotaService _campaignQuotaService = Substitute.For<ICampaignQuotaService>();
    private readonly ILoyaltyService _loyaltyService = Substitute.For<ILoyaltyService>();
    private readonly IFeatureManager _featureManager = Substitute.For<IFeatureManager>();
    private readonly CheckoutOrchestrationService _sut;

    public CheckoutOrchestrationServiceTests()
    {
        _sut = new CheckoutOrchestrationService(
            _addressResolver,
            _cartItemBuilder,
            _shippingValidator,
            _discountApplicator,
            _stockValidator,
            _priceValidator,
            _orderCreation,
            _strategyResolver,
            _inventoryService,
            _cartRepository,
            _orderRepository,
            _paymentTransactionRepository,
            _campaignQuotaService,
            _loyaltyService,
            UnitOfWork,
            DateTimeProvider,
            _featureManager);

        _loyaltyService.HasFreeShippingAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(false);
        _loyaltyService.PreviewRedemptionAsync(
                Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<decimal>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<LoyaltyRedemptionPreview>.Success(new LoyaltyRedemptionPreview(0, 0m)));
        _loyaltyService.RedeemAsync(
                Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<int>(), Arg.Any<decimal>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<int>.Success(0));

        _campaignQuotaService
            .ClaimAsync(
                Arg.Any<IReadOnlyCollection<(Guid CampaignId, global::Domain.Variant.ValueObjects.VariantId VariantId, int Quantity)>>(),
                Arg.Any<Guid>(),
                Arg.Any<Guid>(),
                Arg.Any<CancellationToken>())
            .Returns(ServiceResult.Success());

        SetupUnitOfWorkTransactionPassthrough<ServiceResult<CheckoutOrchestrationService.CheckoutPreparationResult>>();
        SetupUnitOfWorkTransactionPassthrough<CheckoutOrchestrationService.CompensationResult>();

        _inventoryService.ReserveStockForOrderAsync(
                Arg.Any<IReadOnlyCollection<StockReservationRequest>>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(ServiceResult.Success());
    }

    private static CheckoutFromCartCommand NewCommand(Guid? userId = null) =>
        new(
            CartId: Guid.NewGuid(),
            ShippingId: Guid.NewGuid(),
            AddressId: Guid.NewGuid(),
            DiscountCode: null,
            PaymentMethod: null,
            PaymentMethodId: null,
            IdempotencyKey: Guid.NewGuid())
        {
            UserId = userId ?? Guid.NewGuid(),
            IpAddress = "127.0.0.1",
            UserAgent = "agent/1.0"
        };

    private static IReadOnlyList<OrderItemSnapshot> NewItems() =>
        [new OrderItemSnapshotBuilder().WithUnitPrice(100_000m, "IRT").Build()];

    private void StubHappyPath(CheckoutFromCartCommand command, CheckoutResultDto? orderDto = null)
    {
        var receiver = ReceiverInfo.Create("Ali Rezaei", "09121234567");
        var address = DeliveryAddress.Create("Tehran", "Tehran", "Valiasr St 123", "1234567890");
        var items = NewItems();
        orderDto ??= new CheckoutResultDto { OrderId = Guid.NewGuid(), OrderNumber = "ON-1", FinalAmount = 150_000m };

        _strategyResolver
            .ResolveAsync(Arg.Any<Guid?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<ICheckoutPaymentStrategy>.Success(_strategy));
        _addressResolver
            .ResolveAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<(ReceiverInfo, DeliveryAddress)>.Success((receiver, address)));
        _cartItemBuilder
            .BuildAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<CheckoutCartItemsResult>.Success(new CheckoutCartItemsResult(items, 100_000m)));
        _stockValidator
            .ValidateAsync(Arg.Any<IReadOnlyCollection<OrderItemSnapshot>>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult.Success());
        _priceValidator
            .ValidateAsync(Arg.Any<IReadOnlyCollection<OrderItemSnapshot>>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult.Success());
        _shippingValidator
            .ValidateAndCalculateCostAsync(Arg.Any<Guid>(), Arg.Any<decimal>(), Arg.Any<IReadOnlyCollection<OrderItemSnapshot>>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<Money>.Success(Money.FromDecimal(50_000m)));
        _discountApplicator
            .ApplyAsync(Arg.Any<string?>(), Arg.Any<Money>(), Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<OrderItemSnapshot>>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<(Money, Guid?)>.Success((Money.FromDecimal(0m), null)));
        _orderCreation
            .CreateAsync(
                Arg.Any<Guid>(), Arg.Any<ReceiverInfo>(), Arg.Any<DeliveryAddress>(),
                Arg.Any<IReadOnlyCollection<OrderItemSnapshot>>(), Arg.Any<Money>(), Arg.Any<Money>(),
                Arg.Any<Guid?>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<CheckoutResultDto>.Success(orderDto));
        _strategy
            .ExecuteAsync(
                Arg.Any<CheckoutResultDto>(), Arg.Any<global::Domain.Order.ValueObjects.OrderId>(),
                Arg.Any<global::Domain.User.ValueObjects.UserId>(), Arg.Any<Money>(),
                Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call => ServiceResult<CheckoutResultDto>.Success(
                (CheckoutResultDto)call.Arg<CheckoutResultDto>()! with { PaymentAuthority = "AUTH-1" }));
    }

    private static global::Domain.Cart.Aggregates.Cart NewCheckoutableCart(Guid userId)
    {
        var cart = global::Domain.Cart.Aggregates.Cart.CreateForUser(global::Domain.User.ValueObjects.UserId.From(userId), TestClock.UtcNow);
        new CartItemParametersBuilder().AddTo(cart);
        cart.ClearDomainEvents();
        return cart;
    }

    private static global::Domain.Order.Aggregates.Order NewOrder(CheckoutFromCartCommand command)
    {
        var order = new OrderBuilder()
            .WithUserId(UserId.From(command.UserId))
            .WithIdempotencyKey(command.IdempotencyKey)
            .Build();
        order.ClearDomainEvents();
        return order;
    }

    private static CheckoutResultDto ToCheckoutResult(global::Domain.Order.Aggregates.Order order) => new()
    {
        OrderId = order.Id.Value,
        OrderNumber = order.OrderNumber.Value,
        FinalAmount = order.FinalAmount.Amount
    };

    private static Dictionary<string, object?> CompensationMetadata() => new()
    {
        [CheckoutPaymentFailureMetadata.CompensationRequired] = "true"
    };

    [Fact]
    public async Task ProcessCheckoutAsync_ReservesTheStockForTheOrder()
    {
        // The stock is held in the same transaction as the order, so a customer
        // can never pay for an order whose stock was not reserved for them.
        var command = NewCommand();
        var orderDto = new CheckoutResultDto { OrderId = Guid.NewGuid(), OrderNumber = "ON-1", FinalAmount = 150_000m };
        StubHappyPath(command, orderDto);

        var result = await _sut.ProcessCheckoutAsync(command, CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        await _inventoryService.Received(1).ReserveStockForOrderAsync(
            Arg.Is<IReadOnlyCollection<StockReservationRequest>>(items => items!.Count > 0),
            $"ORDER-{orderDto.OrderId}",
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessCheckoutAsync_WhenTheStockCannotBeReserved_DoesNotPay()
    {
        var command = NewCommand();
        StubHappyPath(command);
        _inventoryService
            .ReserveStockForOrderAsync(
                Arg.Any<IReadOnlyCollection<StockReservationRequest>>(),
                Arg.Any<string>(),
                Arg.Any<CancellationToken>())
            .Returns(ServiceResult.Failure("no stock"));

        var result = await _sut.ProcessCheckoutAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        await _strategy.DidNotReceiveWithAnyArgs().ExecuteAsync(
            default!, default!, default!, default!, default!, default!, default, default);
    }

    [Fact]
    public async Task ProcessCheckoutAsync_WhenStrategyResolutionFails_ShortCircuits()
    {
        var command = NewCommand();
        _strategyResolver
            .ResolveAsync(Arg.Any<Guid?>(), Arg.Any<string?>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<ICheckoutPaymentStrategy>.Failure("unsupported"));

        var result = await _sut.ProcessCheckoutAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        await _addressResolver.DidNotReceiveWithAnyArgs().ResolveAsync(default, default, default);
        await _orderCreation.DidNotReceiveWithAnyArgs().CreateAsync(default, default!, default!, default!, default!, default!, default, default, default);
    }

    [Fact]
    public async Task ProcessCheckoutAsync_WhenAddressResolutionFails_ShortCircuits()
    {
        var command = NewCommand();
        StubHappyPath(command);
        _addressResolver
            .ResolveAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<(ReceiverInfo, DeliveryAddress)>.NotFound("user missing"));

        var result = await _sut.ProcessCheckoutAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        await _cartItemBuilder.DidNotReceiveWithAnyArgs().BuildAsync(default, default, default);
        await _orderCreation.DidNotReceiveWithAnyArgs().CreateAsync(default, default!, default!, default!, default!, default!, default, default, default);
    }

    [Fact]
    public async Task ProcessCheckoutAsync_WhenCartBuildFails_ShortCircuits()
    {
        var command = NewCommand();
        StubHappyPath(command);
        _cartItemBuilder
            .BuildAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<CheckoutCartItemsResult>.NotFound("cart missing"));

        var result = await _sut.ProcessCheckoutAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        await _stockValidator.DidNotReceiveWithAnyArgs().ValidateAsync(default!, default);
    }

    [Fact]
    public async Task ProcessCheckoutAsync_WhenStockValidationFails_ShortCircuits()
    {
        var command = NewCommand();
        StubHappyPath(command);
        _stockValidator
            .ValidateAsync(Arg.Any<IReadOnlyCollection<OrderItemSnapshot>>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult.Failure("out of stock"));

        var result = await _sut.ProcessCheckoutAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        await _priceValidator.DidNotReceiveWithAnyArgs().ValidateAsync(default!, default);
        await _orderCreation.DidNotReceiveWithAnyArgs().CreateAsync(default, default!, default!, default!, default!, default!, default, default, default);
    }

    [Fact]
    public async Task ProcessCheckoutAsync_WhenPriceValidationFails_ShortCircuits()
    {
        var command = NewCommand();
        StubHappyPath(command);
        _priceValidator
            .ValidateAsync(Arg.Any<IReadOnlyCollection<OrderItemSnapshot>>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult.Failure("price changed"));

        var result = await _sut.ProcessCheckoutAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        await _shippingValidator.DidNotReceiveWithAnyArgs()
            .ValidateAndCalculateCostAsync(default, default, default!, default);
    }

    [Fact]
    public async Task ProcessCheckoutAsync_WhenShippingValidationFails_ShortCircuits()
    {
        var command = NewCommand();
        StubHappyPath(command);
        _shippingValidator
            .ValidateAndCalculateCostAsync(Arg.Any<Guid>(), Arg.Any<decimal>(), Arg.Any<IReadOnlyCollection<OrderItemSnapshot>>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<Money>.Failure("no shipping"));

        var result = await _sut.ProcessCheckoutAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        await _discountApplicator.DidNotReceiveWithAnyArgs().ApplyAsync(default, default!, default, default!, default);
    }

    [Fact]
    public async Task ProcessCheckoutAsync_WhenDiscountApplicationFails_ShortCircuits()
    {
        var command = NewCommand();
        StubHappyPath(command);
        _discountApplicator
            .ApplyAsync(Arg.Any<string?>(), Arg.Any<Money>(), Arg.Any<Guid>(), Arg.Any<IReadOnlyCollection<OrderItemSnapshot>>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<(Money, Guid?)>.Failure("bad code"));

        var result = await _sut.ProcessCheckoutAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        await _orderCreation.DidNotReceiveWithAnyArgs().CreateAsync(default, default!, default!, default!, default!, default!, default, default, default);
    }

    [Fact]
    public async Task ProcessCheckoutAsync_WhenOrderCreationFails_ShortCircuitsBeforePayment()
    {
        var command = NewCommand();
        StubHappyPath(command);
        _orderCreation
            .CreateAsync(
                Arg.Any<Guid>(), Arg.Any<ReceiverInfo>(), Arg.Any<DeliveryAddress>(),
                Arg.Any<IReadOnlyCollection<OrderItemSnapshot>>(), Arg.Any<Money>(), Arg.Any<Money>(),
                Arg.Any<Guid?>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<CheckoutResultDto>.Conflict("duplicate"));

        var result = await _sut.ProcessCheckoutAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        await _strategy.DidNotReceiveWithAnyArgs().ExecuteAsync(default!, default!, default!, default!, default!, default, default, default);
    }

    [Fact]
    public async Task ProcessCheckoutAsync_WhenStrategyExecutionFails_ReturnsFailureWithoutCartCheckout()
    {
        var command = NewCommand();
        StubHappyPath(command);
        _strategy
            .ExecuteAsync(
                Arg.Any<CheckoutResultDto>(), Arg.Any<global::Domain.Order.ValueObjects.OrderId>(),
                Arg.Any<global::Domain.User.ValueObjects.UserId>(), Arg.Any<Money>(),
                Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<CheckoutResultDto>.Failure("pay failed"));
        var cart = NewCheckoutableCart(command.UserId);
        _cartRepository
            .FindByIdAsync(Arg.Any<CartId>(), Arg.Any<CancellationToken>())
            .Returns(cart);

        var result = await _sut.ProcessCheckoutAsync(command, CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        cart.IsCheckedOut.ShouldBeFalse();
    }

    [Fact]
    public async Task ProcessCheckoutAsync_WhenAllStepsSucceed_ChecksOutCartAndReturnsStrategyResult()
    {
        var command = NewCommand();
        var orderDto = new CheckoutResultDto { OrderId = Guid.NewGuid(), OrderNumber = "ON-9", FinalAmount = 150_000m };
        StubHappyPath(command, orderDto);
        var cart = NewCheckoutableCart(command.UserId);
        _cartRepository
            .FindByIdAsync(Arg.Any<CartId>(), Arg.Any<CancellationToken>())
            .Returns(cart);

        var result = await _sut.ProcessCheckoutAsync(command, CancellationToken.None);

        result.ShouldBeSuccess();
        result.Value.PaymentAuthority.ShouldBe("AUTH-1");
        result.Value.OrderId.ShouldBe(orderDto.OrderId);
        cart.IsCheckedOut.ShouldBeTrue();
        _cartRepository.Received(1).Update(cart);
    }

    [Fact]
    public async Task ProcessCheckoutAsync_WhenCartNoLongerExists_StillReturnsSuccess()
    {
        var command = NewCommand();
        StubHappyPath(command);
        _cartRepository
            .FindByIdAsync(Arg.Any<CartId>(), Arg.Any<CancellationToken>())
            .Returns((global::Domain.Cart.Aggregates.Cart?)null);

        var result = await _sut.ProcessCheckoutAsync(command, CancellationToken.None);

        result.ShouldBeSuccess();
        _cartRepository.DidNotReceiveWithAnyArgs().Update(default!);
    }

    [Fact]
    public async Task ProcessCheckoutAsync_PassesSubtotalAndItemsBetweenSteps()
    {
        var command = NewCommand();
        StubHappyPath(command);

        await _sut.ProcessCheckoutAsync(command, CancellationToken.None);

        await _shippingValidator.Received(1).ValidateAndCalculateCostAsync(
            command.ShippingId,
            100_000m,
            Arg.Is<IReadOnlyCollection<OrderItemSnapshot>>(items => items!.Count == 1),
            Arg.Any<CancellationToken>());
        await _discountApplicator.Received(1).ApplyAsync(command.DiscountCode, Arg.Is<Money>(m => m!.Amount == 100_000m), command.UserId, Arg.Any<IReadOnlyCollection<OrderItemSnapshot>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessCheckoutAsync_WhenExternalGatewayFails_CompensatesAndRetriesSameOrder()
    {
        var command = NewCommand();
        var order = NewOrder(command);
        var orderDto = ToCheckoutResult(order);
        StubHappyPath(command, orderDto);
        _strategy.Code.Returns(PaymentMethodCode.Zarinpal);
        _orderRepository.FindByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        var idempotencyLookups = 0;
        _orderRepository.FindByIdempotencyKeyAsync(command.IdempotencyKey, Arg.Any<CancellationToken>())
            .Returns(_ => idempotencyLookups++ == 0
                ? null
                : order);
        _inventoryService.RollbackReservationsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult.Success());
        var paymentAttempts = 0;
        _strategy.ExecuteAsync(
                Arg.Any<CheckoutResultDto>(), Arg.Any<OrderId>(), Arg.Any<UserId>(), Arg.Any<Money>(),
                Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                paymentAttempts++;
                if (paymentAttempts == 1)
                {
                    return ServiceResult<CheckoutResultDto>.Failure(
                        Error.ExternalService("timeout").WithMetadata(CompensationMetadata()));
                }

                return ServiceResult<CheckoutResultDto>.Success(
                    call.Arg<CheckoutResultDto>()! with { PaymentAuthority = "AUTH-RETRY" });
            });

        var first = await _sut.ProcessCheckoutAsync(command, CancellationToken.None);

        first.Error.Type.ShouldBe(ErrorType.ExternalService);
        order.IsCancelled.ShouldBeTrue();
        order.CancellationReason.ShouldBe(global::Domain.Order.Aggregates.Order.CheckoutPaymentFailureCancellationReason);
        await _inventoryService.Received(1).RollbackReservationsAsync(
            $"ORDER-{order.Id.Value}", Arg.Any<CancellationToken>());

        var second = await _sut.ProcessCheckoutAsync(command, CancellationToken.None);

        second.ShouldBeSuccess();
        second.Value.PaymentAuthority.ShouldBe("AUTH-RETRY");
        order.Status.ShouldBe(OrderStatusValue.Pending);
        paymentAttempts.ShouldBe(2);
        await _inventoryService.Received(2).ReserveStockForOrderAsync(
            Arg.Any<IReadOnlyCollection<StockReservationRequest>>(),
            $"ORDER-{order.Id.Value}",
            Arg.Any<CancellationToken>());
        await _orderCreation.Received(1).CreateAsync(
            Arg.Any<Guid>(), Arg.Any<ReceiverInfo>(), Arg.Any<DeliveryAddress>(),
            Arg.Any<IReadOnlyCollection<OrderItemSnapshot>>(), Arg.Any<Money>(), Arg.Any<Money>(),
            Arg.Any<Guid?>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessCheckoutAsync_WhenAuthorityPersistenceFails_RecordsFailedRecoveryAndCancelsOrder()
    {
        var command = NewCommand();
        var order = NewOrder(command);
        var orderDto = ToCheckoutResult(order);
        StubHappyPath(command, orderDto);
        _strategy.Code.Returns(PaymentMethodCode.Zarinpal);
        _orderRepository.FindByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        _orderRepository.FindByIdempotencyKeyAsync(command.IdempotencyKey, Arg.Any<CancellationToken>())
            .Returns((global::Domain.Order.Aggregates.Order?)null);
        _inventoryService.RollbackReservationsAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult.Success());
        var authority = "A" + new string('8', 24);
        var transactionId = Guid.NewGuid();
        var metadata = CompensationMetadata();
        metadata[CheckoutPaymentFailureMetadata.Authority] = authority;
        metadata[CheckoutPaymentFailureMetadata.PaymentUrl] = $"https://pay.example/{authority}";
        metadata[CheckoutPaymentFailureMetadata.TransactionId] = transactionId.ToString("N");
        _strategy.ExecuteAsync(
                Arg.Any<CheckoutResultDto>(), Arg.Any<OrderId>(), Arg.Any<UserId>(), Arg.Any<Money>(),
                Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(ServiceResult<CheckoutResultDto>.Failure(
                Error.Infrastructure("database unavailable").WithMetadata(metadata)));
        PaymentTransaction? recovery = null;
        await _paymentTransactionRepository.AddAsync(
            Arg.Do<PaymentTransaction>(transaction => recovery = transaction),
            Arg.Any<CancellationToken>());

        var result = await _sut.ProcessCheckoutAsync(command, CancellationToken.None);

        result.Error.Type.ShouldBe(ErrorType.Infrastructure);
        order.IsCancelled.ShouldBeTrue();
        order.IsPaid.ShouldBeFalse();
        recovery.ShouldNotBeNull();
        recovery!.Id.Value.ShouldBe(transactionId);
        recovery.Authority.Value.ShouldBe(authority);
        recovery.Status.ShouldBe(PaymentStatus.Failed);
        recovery.IsSuccessful().ShouldBeFalse();
        recovery.ErrorMessage.ShouldStartWith("Reconciliation:");
        await _inventoryService.Received(1).RollbackReservationsAsync(
            $"ORDER-{order.Id.Value}", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ProcessCheckoutAsync_PositiveZarinPalPaymentRunsOutsidePreparationTransaction()
    {
        var command = NewCommand();
        var order = NewOrder(command);
        var orderDto = ToCheckoutResult(order);
        StubHappyPath(command, orderDto);
        _strategy.Code.Returns(PaymentMethodCode.Zarinpal);
        _orderRepository.FindByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        _orderRepository.FindByIdempotencyKeyAsync(command.IdempotencyKey, Arg.Any<CancellationToken>())
            .Returns((global::Domain.Order.Aggregates.Order?)null);
        var transactionDepth = 0;
        UnitOfWork.ExecuteTransactionAsync(
                Arg.Any<Func<CancellationToken, Task<ServiceResult<CheckoutOrchestrationService.CheckoutPreparationResult>>>>(),
                Arg.Any<Func<ServiceResult<CheckoutOrchestrationService.CheckoutPreparationResult>, bool>>(),
                Arg.Any<CancellationToken>())
            .Returns(async call =>
            {
                transactionDepth++;
                try
                {
                    return await call.Arg<Func<CancellationToken, Task<ServiceResult<CheckoutOrchestrationService.CheckoutPreparationResult>>>>()!(
                        call.Arg<CancellationToken>());
                }
                finally
                {
                    transactionDepth--;
                }
            });
        _strategy.ExecuteAsync(
                Arg.Any<CheckoutResultDto>(), Arg.Any<OrderId>(), Arg.Any<UserId>(), Arg.Any<Money>(),
                Arg.Any<string>(), Arg.Any<string?>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(call =>
            {
                transactionDepth.ShouldBe(0);
                return ServiceResult<CheckoutResultDto>.Success(call.Arg<CheckoutResultDto>()!);
            });

        var result = await _sut.ProcessCheckoutAsync(command, CancellationToken.None);

        result.ShouldBeSuccess();
        transactionDepth.ShouldBe(0);
    }

    [Fact]
    public async Task ProcessCheckoutAsync_WhenRiskScoringEnabled_HashesIpAndUserAgentOnTheOrder()
    {
        var command = NewCommand();
        var order = NewOrder(command);
        var orderDto = ToCheckoutResult(order);
        StubHappyPath(command, orderDto);
        _featureManager.IsEnabledAsync(FeatureFlags.RiskScoring).Returns(true);
        _orderRepository.FindByIdempotencyKeyAsync(command.IdempotencyKey, Arg.Any<CancellationToken>())
            .Returns((global::Domain.Order.Aggregates.Order?)null);
        _orderRepository.FindByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);

        var result = await _sut.ProcessCheckoutAsync(command, CancellationToken.None);

        result.ShouldBeSuccess();
        order.IpHash.ShouldBe(RiskSignalHasher.HashIp(command.IpAddress));
        order.UserAgentHash.ShouldBe(RiskSignalHasher.HashUserAgent(command.UserAgent));
        order.IpHash!.ShouldNotContain("127.0.0.1");
        _orderRepository.Received(1).Update(order, Arg.Any<byte[]?>());
    }

    [Fact]
    public async Task ProcessCheckoutAsync_WhenRiskScoringDisabled_LeavesRiskSignalsUntouched()
    {
        var command = NewCommand();
        var order = NewOrder(command);
        var orderDto = ToCheckoutResult(order);
        StubHappyPath(command, orderDto);
        _featureManager.IsEnabledAsync(FeatureFlags.RiskScoring).Returns(false);
        _orderRepository.FindByIdempotencyKeyAsync(command.IdempotencyKey, Arg.Any<CancellationToken>())
            .Returns((global::Domain.Order.Aggregates.Order?)null);
        _orderRepository.FindByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);

        var result = await _sut.ProcessCheckoutAsync(command, CancellationToken.None);

        result.ShouldBeSuccess();
        order.IpHash.ShouldBeNull();
        order.UserAgentHash.ShouldBeNull();
        _orderRepository.DidNotReceive().Update(Arg.Any<global::Domain.Order.Aggregates.Order>(), Arg.Any<byte[]?>());
    }
}
