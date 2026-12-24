using Application.Campaign.Contracts;
using Application.Loyalty.Contracts;
using Application.Order.Features.Commands.CheckoutFromCart;
using Application.Order.Features.Commands.CheckoutFromCart.Interfaces;
using Application.Order.Features.Shared;
using Application.Inventory.Contracts;
using Application.Risk.Services;
using Domain.Cart.Interfaces;
using Domain.Cart.ValueObjects;
using Domain.Inventory.ValueObjects;
using Domain.Order.Interfaces;
using Domain.Order.ValueObjects;
using Domain.Payment.Aggregates;
using Domain.Payment.Interfaces;
using Domain.Payment.ValueObjects;
using Domain.User.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Order.Features.Commands.CheckoutFromCart.Services;

public class CheckoutOrchestrationService(
    ICheckoutAddressResolverService addressResolver,
    ICheckoutCartItemBuilderService cartItemBuilder,
    ICheckoutShippingValidatorService shippingValidator,
    ICheckoutDiscountApplicatorService discountApplicator,
    ICheckoutStockValidatorService stockValidator,
    ICheckoutPriceValidatorService priceValidator,
    ICheckoutOrderCreationService orderCreation,
    ICheckoutPaymentStrategyResolver paymentStrategyResolver,
    IInventoryService inventoryService,
    ICartRepository cartRepository,
    IOrderRepository orderRepository,
    IPaymentTransactionRepository paymentTransactionRepository,
    ICampaignQuotaService campaignQuotaService,
    ILoyaltyService loyaltyService,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider,
    IFeatureManager featureManager) : ICheckoutOrchestrationService
{
    public async Task<ServiceResult<CheckoutResultDto>> ProcessCheckoutAsync(
        CheckoutFromCartCommand command, CancellationToken ct)
    {
        var strategyResult = await paymentStrategyResolver.ResolveAsync(
            command.PaymentMethodId, command.PaymentMethod, ct);
        if (!strategyResult.IsSuccess)
            return ServiceResult<CheckoutResultDto>.Failure(strategyResult.Error!);

        var strategy = strategyResult.Value!;
        var preparation = await unitOfWork.ExecuteTransactionAsync(
            cancellationToken => PrepareCheckoutAsync(command, strategy, cancellationToken),
            result => result.IsSuccess && result.Value.CompletedResult?.IsSuccess != false,
            ct);

        if (preparation.IsFailure)
            return ServiceResult<CheckoutResultDto>.Failure(preparation.Error);

        if (preparation.Value.CompletedResult is not null)
            return preparation.Value.CompletedResult;

        var orderDto = preparation.Value.Order;
        var paymentOutcome = await strategy.ExecuteAsync(
            orderDto,
            OrderId.From(orderDto.OrderId),
            UserId.From(command.UserId),
            Money.FromDecimal(orderDto.FinalAmount),
            command.IpAddress,
            command.UserAgent,
            command.IdempotencyKey,
            ct);

        if (paymentOutcome.IsFailure)
        {
            return RequiresCompensation(paymentOutcome)
                ? await CompensatePaymentFailureAsync(orderDto, paymentOutcome, ct)
                : paymentOutcome;
        }

        await CompleteCartAsync(command.CartId, ct);
        return paymentOutcome;
    }

    private async Task<ServiceResult<CheckoutPreparationResult>> PrepareCheckoutAsync(
        CheckoutFromCartCommand command,
        ICheckoutPaymentStrategy strategy,
        CancellationToken ct)
    {
        var existingOrder = await orderRepository.FindByIdempotencyKeyAsync(command.IdempotencyKey, ct);
        if (existingOrder is not null)
            return await ResumeExternalPaymentAsync(existingOrder, command, strategy, ct);

        var addressResult = await addressResolver.ResolveAsync(command.UserId, command.AddressId, ct);
        if (!addressResult.IsSuccess)
            return ServiceResult<CheckoutPreparationResult>.Failure(addressResult.Error!);

        var cartItemsResult = await cartItemBuilder.BuildAsync(command.CartId, command.UserId, ct);
        if (!cartItemsResult.IsSuccess)
            return ServiceResult<CheckoutPreparationResult>.Failure(cartItemsResult.Error!);

        var stockResult = await stockValidator.ValidateAsync(cartItemsResult.Value!.Items, ct);
        if (!stockResult.IsSuccess)
            return ServiceResult<CheckoutPreparationResult>.Failure(stockResult.Error!);

        var priceResult = await priceValidator.ValidateAsync(cartItemsResult.Value!.Items, ct);
        if (!priceResult.IsSuccess)
            return ServiceResult<CheckoutPreparationResult>.Failure(priceResult.Error!);

        var shippingResult = await shippingValidator.ValidateAndCalculateCostAsync(
            command.ShippingId,
            cartItemsResult.Value!.SubTotal,
            cartItemsResult.Value!.Items,
            ct);
        if (!shippingResult.IsSuccess)
            return ServiceResult<CheckoutPreparationResult>.Failure(shippingResult.Error!);

        var discountResult = await discountApplicator.ApplyAsync(
            command.DiscountCode,
            Money.FromDecimal(cartItemsResult.Value!.SubTotal),
            command.UserId,
            cartItemsResult.Value!.Items,
            ct);
        if (!discountResult.IsSuccess)
            return ServiceResult<CheckoutPreparationResult>.Failure(discountResult.Error!);

        var (receiverInfo, deliveryAddress) = addressResult.Value!;
        var (discountAmount, discountCodeId) = discountResult.Value!;

        var shippingCost = shippingResult.Value!;
        if (await loyaltyService.HasFreeShippingAsync(command.UserId, ct))
            shippingCost = Money.Zero(shippingCost.Currency);

        var amountAfterDiscounts = cartItemsResult.Value!.SubTotal - discountAmount.Amount;
        var loyaltyPoints = 0;
        var loyaltyAmount = Money.Zero(discountAmount.Currency);

        if (command.LoyaltyPoints > 0)
        {
            var preview = await loyaltyService.PreviewRedemptionAsync(
                command.UserId,
                command.LoyaltyPoints,
                amountAfterDiscounts,
                ct);

            if (!preview.IsSuccess)
                return ServiceResult<CheckoutPreparationResult>.Failure(preview.Error!);

            loyaltyPoints = preview.Value!.Points;
            loyaltyAmount = Money.Create(preview.Value.Amount, discountAmount.Currency);
        }

        var totalDiscount = discountAmount.Amount + loyaltyAmount.Amount > cartItemsResult.Value!.SubTotal
            ? Money.Create(cartItemsResult.Value!.SubTotal, discountAmount.Currency)
            : Money.Create(discountAmount.Amount + loyaltyAmount.Amount, discountAmount.Currency);

        var orderResult = await orderCreation.CreateAsync(
            command.UserId,
            receiverInfo,
            deliveryAddress,
            cartItemsResult.Value!.Items,
            shippingCost,
            totalDiscount,
            discountCodeId,
            command.IdempotencyKey,
            ct);

        if (!orderResult.IsSuccess)
            return ServiceResult<CheckoutPreparationResult>.Failure(orderResult.Error!);

        var orderDto = orderResult.Value!;

        if (await featureManager.IsEnabledAsync(FeatureFlags.RiskScoring))
            await RecordRiskSignalsAsync(orderDto.OrderId, command, ct);

        if (loyaltyPoints > 0)
        {
            var redemption = await loyaltyService.RedeemAsync(
                command.UserId,
                orderDto.OrderId,
                loyaltyPoints,
                amountAfterDiscounts,
                ct);

            if (!redemption.IsSuccess)
                return ServiceResult<CheckoutPreparationResult>.Failure(redemption.Error!);
        }
        var reserveResult = await ReserveStockAsync(
            cartItemsResult.Value!.Items.Select(item => new StockReservationRequest(
                item.VariantId,
                StockQuantity.Create(item.Quantity),
                null)).ToList(),
            orderDto.OrderId,
            ct);

        if (!reserveResult.IsSuccess)
            return ServiceResult<CheckoutPreparationResult>.Failure(reserveResult.Error!);

        var claimResult = await campaignQuotaService.ClaimAsync(
            cartItemsResult.Value!.Items
                .Where(item => item.CampaignId.HasValue)
                .Select(item => (item.CampaignId!.Value, item.VariantId, item.Quantity))
                .ToList(),
            orderDto.OrderId,
            command.UserId,
            ct);

        if (!claimResult.IsSuccess)
            return ServiceResult<CheckoutPreparationResult>.Failure(claimResult.Error!);

        return await CompletePreparationAsync(command, strategy, orderDto, ct);
    }

    private async Task<ServiceResult<CheckoutPreparationResult>> ResumeExternalPaymentAsync(
        Domain.Order.Aggregates.Order order,
        CheckoutFromCartCommand command,
        ICheckoutPaymentStrategy strategy,
        CancellationToken ct)
    {
        if (order.UserId != UserId.From(command.UserId))
            return ServiceResult<CheckoutPreparationResult>.Forbidden("این کلید یکتا متعلق به کاربر دیگری است.");

        if (strategy.Code != PaymentMethodCode.Zarinpal || order.FinalAmount.Amount <= 0 || order.IsPaid)
            return ServiceResult<CheckoutPreparationResult>.Conflict("سفارش قبلاً ثبت شده است.");

        if (order.Status == OrderStatusValue.Cancelled)
        {
            if (!string.Equals(
                    order.CancellationReason,
                    Domain.Order.Aggregates.Order.CheckoutPaymentFailureCancellationReason,
                    StringComparison.Ordinal))
            {
                return ServiceResult<CheckoutPreparationResult>.Conflict("سفارش لغوشده قابل تلاش مجدد نیست.");
            }

            var reserveResult = await ReserveStockAsync(
                order.OrderItems.Select(item => new StockReservationRequest(
                    item.VariantId,
                    StockQuantity.Create(item.Quantity),
                    null)).ToList(),
                order.Id.Value,
                ct);

            if (!reserveResult.IsSuccess)
                return ServiceResult<CheckoutPreparationResult>.Failure(reserveResult.Error!);

            order.RetryPaymentAfterCheckoutFailure();
            orderRepository.Update(order);
            await unitOfWork.SaveChangesAsync(ct);
        }
        else if (order.Status == OrderStatusValue.Created)
        {
            var reserveResult = await ReserveStockAsync(
                order.OrderItems.Select(item => new StockReservationRequest(
                    item.VariantId,
                    StockQuantity.Create(item.Quantity),
                    null)).ToList(),
                order.Id.Value,
                ct);

            if (!reserveResult.IsSuccess)
                return ServiceResult<CheckoutPreparationResult>.Failure(reserveResult.Error!);

            order.MoveToPending();
            orderRepository.Update(order);
            await unitOfWork.SaveChangesAsync(ct);
        }
        else if (order.Status != OrderStatusValue.Pending)
        {
            return ServiceResult<CheckoutPreparationResult>.Conflict("وضعیت سفارش برای تلاش مجدد پرداخت معتبر نیست.");
        }

        return ServiceResult<CheckoutPreparationResult>.Success(
            new CheckoutPreparationResult(ToCheckoutResult(order), null));
    }

    private async Task<ServiceResult<CheckoutPreparationResult>> CompletePreparationAsync(
        CheckoutFromCartCommand command,
        ICheckoutPaymentStrategy strategy,
        CheckoutResultDto orderDto,
        CancellationToken ct)
    {
        var requiresExternalPayment = strategy.Code == PaymentMethodCode.Zarinpal && orderDto.FinalAmount > 0;
        if (requiresExternalPayment)
        {
            var order = await orderRepository.FindByIdAsync(OrderId.From(orderDto.OrderId), ct);
            if (order is null)
                return ServiceResult<CheckoutPreparationResult>.NotFound("سفارش ایجادشده یافت نشد.");

            if (order.Status == OrderStatusValue.Created)
                order.MoveToPending();

            orderRepository.Update(order);
            await unitOfWork.SaveChangesAsync(ct);
            return ServiceResult<CheckoutPreparationResult>.Success(
                new CheckoutPreparationResult(orderDto, null));
        }

        var paymentOutcome = await strategy.ExecuteAsync(
            orderDto,
            OrderId.From(orderDto.OrderId),
            UserId.From(command.UserId),
            Money.FromDecimal(orderDto.FinalAmount),
            command.IpAddress,
            command.UserAgent,
            command.IdempotencyKey,
            ct);

        if (paymentOutcome.IsSuccess)
            await CompleteCartAsync(command.CartId, ct);

        return ServiceResult<CheckoutPreparationResult>.Success(
            new CheckoutPreparationResult(orderDto, paymentOutcome));
    }

    private Task<ServiceResult> ReserveStockAsync(
        IReadOnlyCollection<StockReservationRequest> items,
        Guid orderId,
        CancellationToken ct)
        => inventoryService.ReserveStockForOrderAsync(items, $"ORDER-{orderId}", ct);

    private async Task RecordRiskSignalsAsync(
        Guid orderId,
        CheckoutFromCartCommand command,
        CancellationToken ct)
    {
        var order = await orderRepository.FindByIdAsync(OrderId.From(orderId), ct);
        if (order is null)
            return;

        order.RecordRiskSignals(
            RiskSignalHasher.HashIp(command.IpAddress),
            RiskSignalHasher.HashUserAgent(command.UserAgent));
        orderRepository.Update(order);
        await unitOfWork.SaveChangesAsync(ct);
    }

    private async Task CompleteCartAsync(Guid cartId, CancellationToken ct)
    {
        var cart = await cartRepository.FindByIdAsync(CartId.From(cartId), ct);
        if (cart is not null)
        {
            cart.Checkout(dateTimeProvider.UtcNow);
            cartRepository.Update(cart);
        }

        await unitOfWork.SaveChangesAsync(ct);
    }

    private async Task<ServiceResult<CheckoutResultDto>> CompensatePaymentFailureAsync(
        CheckoutResultDto orderDto,
        ServiceResult<CheckoutResultDto> paymentOutcome,
        CancellationToken ct)
    {
        var authority = ReadMetadata(paymentOutcome, CheckoutPaymentFailureMetadata.Authority);
        var paymentUrl = ReadMetadata(paymentOutcome, CheckoutPaymentFailureMetadata.PaymentUrl);
        var transactionIdValue = ReadMetadata(paymentOutcome, CheckoutPaymentFailureMetadata.TransactionId);

        var compensation = await unitOfWork.ExecuteTransactionAsync(async cancellationToken =>
        {
            if (!string.IsNullOrWhiteSpace(authority))
            {
                var existingTransaction = await paymentTransactionRepository.GetByAuthorityAsync(authority, cancellationToken);
                if (existingTransaction is not null &&
                    (existingTransaction.IsPending() ||
                     existingTransaction.Status == PaymentStatus.Processing ||
                     existingTransaction.IsSuccessful()))
                {
                    return new CompensationResult(ServiceResult<CheckoutResultDto>.Success(orderDto with
                    {
                        PaymentUrl = paymentUrl,
                        PaymentAuthority = existingTransaction.Authority.Value,
                        PaymentTransactionId = existingTransaction.Id.Value,
                        IsPaid = existingTransaction.IsSuccessful(),
                        PaymentMethodCode = PaymentMethodCode.Zarinpal
                    }), true);
                }
            }

            await campaignQuotaService.ReleaseForOrderAsync(orderDto.OrderId, cancellationToken);

            var rollbackResult = await inventoryService.RollbackReservationsAsync(
                $"ORDER-{orderDto.OrderId}", cancellationToken);
            if (rollbackResult.IsFailure)
            {
                return new CompensationResult(
                    ServiceResult<CheckoutResultDto>.Failure(
                        Error.Infrastructure("آزادسازی رزرو پس از شکست پرداخت کامل نشد.")),
                    false);
            }

            var order = await orderRepository.FindByIdAsync(OrderId.From(orderDto.OrderId), cancellationToken);
            if (order is null || order.IsPaid || (!order.IsCancelled && !order.CanBeCancelled()))
            {
                return new CompensationResult(
                    ServiceResult<CheckoutResultDto>.Failure(
                        Error.Infrastructure("لغو سفارش پس از شکست پرداخت با وضعیت امن تکمیل نشد.")),
                    false);
            }

            if (!order.IsCancelled)
                order.Cancel(Domain.Order.Aggregates.Order.CheckoutPaymentFailureCancellationReason);

            orderRepository.Update(order);

            if (!string.IsNullOrWhiteSpace(authority))
            {
                if (!Guid.TryParse(transactionIdValue, out var transactionId))
                {
                    return new CompensationResult(
                        ServiceResult<CheckoutResultDto>.Failure(
                            Error.Infrastructure("شناسه تراکنش برای ثبت بازیابی پرداخت معتبر نیست.")),
                        false);
                }

                var existingTransaction = await paymentTransactionRepository.GetByAuthorityAsync(authority, cancellationToken);
                if (existingTransaction is null)
                {
                    var recoveryTransaction = PaymentTransaction.InitiateWithId(
                        PaymentTransactionId.From(transactionId),
                        OrderId.From(orderDto.OrderId),
                        UserId.From(order.UserId.Value),
                        authority,
                        order.FinalAmount.Amount,
                        PaymentMethodCode.Zarinpal,
                        dateTimeProvider.UtcNow,
                        $"بازیابی شکست تکمیل Checkout برای سفارش {order.OrderNumber.Value}");

                    recoveryTransaction.MarkAsFailed(
                        dateTimeProvider.UtcNow,
                        "Reconciliation: checkout completion failed after gateway initiation; authority verification is required.");
                    await paymentTransactionRepository.AddAsync(recoveryTransaction, cancellationToken);
                }
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);
            return new CompensationResult(paymentOutcome, true);
        }, result => result.Commit, ct);

        return compensation.Result;
    }

    private static bool RequiresCompensation(ServiceResult<CheckoutResultDto> result)
        => string.Equals(
            ReadMetadata(result, CheckoutPaymentFailureMetadata.CompensationRequired),
            "true",
            StringComparison.Ordinal);

    private static string? ReadMetadata(ServiceResult<CheckoutResultDto> result, string key)
    {
        if (result.Error.Metadata is null ||
            !result.Error.Metadata.TryGetValue(key, out var value))
        {
            return null;
        }

        return value?.ToString();
    }

    private static CheckoutResultDto ToCheckoutResult(Domain.Order.Aggregates.Order order)
        => new()
        {
            OrderId = order.Id.Value,
            OrderNumber = order.OrderNumber.Value,
            FinalAmount = order.FinalAmount.Amount,
            IsPaid = order.IsPaid,
            PaymentTransactionId = order.PaymentTransactionId?.Value
        };

    public sealed record CheckoutPreparationResult(
        CheckoutResultDto Order,
        ServiceResult<CheckoutResultDto>? CompletedResult);

    public sealed record CompensationResult(
        ServiceResult<CheckoutResultDto> Result,
        bool Commit);
}
