using Application.Common.Exceptions;
using Application.Wallet.Features.Shared;
using Domain.User.Interfaces;
using Application.Order.Features.Commands.CheckoutFromCart.Interfaces;
using Application.Order.Features.Shared;
using Domain.Order.Interfaces;
using Domain.Order.ValueObjects;
using Domain.Payment.Aggregates;
using Domain.Payment.Interfaces;
using Domain.User.ValueObjects;
using Domain.Wallet.Exceptions;
using Domain.Wallet.Interfaces;
using SharedKernel.Abstractions.Interfaces;
using SharedKernel.Exceptions;

namespace Application.Order.Features.Commands.CheckoutFromCart.Services.Strategies;

public sealed class WalletCheckoutPaymentStrategy(
    IWalletRepository walletRepository,
    IWalletLedgerRepository ledgerRepository,
    IUserRepository userRepository,
    IOrderRepository orderRepository,
    IPaymentTransactionRepository paymentTransactionRepository,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider,
    IAuditService auditService) : ICheckoutPaymentStrategy
{
    public string Code => "wallet";

    public async Task<ServiceResult<CheckoutResultDto>> ExecuteAsync(
        CheckoutResultDto orderResult,
        OrderId orderId,
        UserId userId,
        Money finalAmount,
        string ipAddress,
        string? userAgent,
        Guid idempotencyKey,
        CancellationToken ct)
    {
        try
        {
            if (finalAmount.Amount <= 0)
                return await SettleFreeOrderAsync(orderResult, orderId, userId, idempotencyKey, ct);

            var alreadyProcessed = await walletRepository
                .HasIdempotencyKeyAsync(userId, idempotencyKey.ToString(), ct);

            if (!alreadyProcessed)
            {
                if (!await WalletOwnerActivityPolicy.CanStartNewOperationAsync(userRepository, userId, ct))
                    return ServiceResult<CheckoutResultDto>.Failure(WalletOwnerActivityPolicy.InactiveOwnerMessage);

                var wallet = await walletRepository.GetByUserIdForUpdateAsync(userId, ct);
                if (wallet is null)
                    return ServiceResult<CheckoutResultDto>.NotFound("کیف پول یافت نشد.");

                // Wallets are denominated in IRR while order totals arrive
                // in the catalog currency (IRT); convert before debiting
                // instead of letting the Money operation throw a 500.
                var debitAmount = ConvertToWalletCurrency(finalAmount, wallet.Balance.Currency);
                if (debitAmount is null)
                {
                    return ServiceResult<CheckoutResultDto>.Failure(
                        "ارز کیف پول با ارز سفارش مطابقت ندارد.", ErrorType.BusinessRule);
                }

                // The idempotency key makes the debit replayable: a repeated
                // checkout with the same key is recognised instead of charged
                // twice.
                var ledgerEntry = wallet.DebitWithLedger(
                    debitAmount,
                    $"پرداخت سفارش {orderResult.OrderNumber}",
                    $"ORDER-{orderId.Value}",
                    dateTimeProvider.UtcNow,
                    idempotencyKey.ToString("N"));

                walletRepository.Update(wallet);
                await ledgerRepository.AddAsync(ledgerEntry, ct);
            }

            return await SettlePaidOrderAsync(orderResult, orderId, userId, finalAmount, idempotencyKey, ct);
        }
        catch (InsufficientWalletBalanceException ex)
        {
            return ServiceResult<CheckoutResultDto>.Failure(ex.Message, ErrorType.BusinessRule);
        }
        catch (WalletInactiveException)
        {
            return ServiceResult<CheckoutResultDto>.Failure("کیف پول شما غیرفعال است.");
        }
        catch (ConcurrencyException)
        {
            await auditService.LogSystemEventAsync(
                "WalletCheckoutConcurrencyConflict",
                $"تعارض همزمانی در پرداخت با کیف پول برای سفارش {orderId.Value}", ct);
            return ServiceResult<CheckoutResultDto>.Failure(Error.Conflict(
                ErrorCode.ConcurrencyConflict,
                "تعارض همزمانی رخ داد. لطفاً مجدداً تلاش کنید."));
        }
        catch (DomainException ex)
        {
            return ServiceResult<CheckoutResultDto>.Failure(ex.Message, ErrorType.BusinessRule);
        }
        catch (InvalidOperationException)
        {
            // Money currency mismatches surface as InvalidOperationException
            // from the value object; a checkout must never 500 on them.
            return ServiceResult<CheckoutResultDto>.Failure(
                "ارز کیف پول با ارز سفارش مطابقت ندارد.", ErrorType.BusinessRule);
        }
    }

    private static Money? ConvertToWalletCurrency(Money amount, string walletCurrency)
    {
        if (string.Equals(amount.Currency, walletCurrency, StringComparison.OrdinalIgnoreCase))
            return amount;

        if (string.Equals(walletCurrency, "IRR", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(amount.Currency, "IRT", StringComparison.OrdinalIgnoreCase))
            return Money.Create(amount.Amount * 10m, walletCurrency);

        if (string.Equals(walletCurrency, "IRT", StringComparison.OrdinalIgnoreCase) &&
            string.Equals(amount.Currency, "IRR", StringComparison.OrdinalIgnoreCase))
            return Money.Create(amount.Amount / 10m, walletCurrency);

        return null;
    }

    private async Task<ServiceResult<CheckoutResultDto>> SettlePaidOrderAsync(
        CheckoutResultDto orderResult,
        OrderId orderId,
        UserId userId,
        Money finalAmount,
        Guid idempotencyKey,
        CancellationToken ct)
    {
        var order = await orderRepository.FindByIdAsync(orderId, ct);
        if (order is null)
            return ServiceResult<CheckoutResultDto>.NotFound("سفارش یافت نشد.");

        if (order.IsPaid)
        {
            await unitOfWork.SaveChangesAsync(ct);
            return ServiceResult<CheckoutResultDto>.Success(orderResult with
            {
                PaymentUrl = null,
                PaymentAuthority = null,
                PaymentTransactionId = order.PaymentTransactionId?.Value,
                IsPaid = true,
                PaymentMethodCode = Code
            });
        }

        var now = dateTimeProvider.UtcNow;
        var authority = $"WALLET-{idempotencyKey:N}";
        var transaction = PaymentTransaction.Initiate(
            orderId,
            userId,
            authority,
            finalAmount.Amount,
            "Wallet",
            now,
            description: $"پرداخت سفارش {order.OrderNumber.Value} از کیف پول");

        transaction.MarkAsSuccess(
            refId: now.Ticks,
            now: now,
            fee: 0);

        await paymentTransactionRepository.AddAsync(transaction, ct);

        order.MarkAsPaid(transaction.Id);
        orderRepository.Update(order);

        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<CheckoutResultDto>.Success(orderResult with
        {
            PaymentUrl = null,
            PaymentAuthority = authority,
            PaymentTransactionId = transaction.Id.Value,
            IsPaid = true,
            PaymentMethodCode = Code
        });
    }

    private async Task<ServiceResult<CheckoutResultDto>> SettleFreeOrderAsync(
        CheckoutResultDto orderResult,
        OrderId orderId,
        UserId userId,
        Guid idempotencyKey,
        CancellationToken ct)
    {
        var order = await orderRepository.FindByIdAsync(orderId, ct);
        if (order is null)
            return ServiceResult<CheckoutResultDto>.NotFound("سفارش یافت نشد.");

        if (order.IsPaid)
        {
            await unitOfWork.SaveChangesAsync(ct);
            return ServiceResult<CheckoutResultDto>.Success(orderResult with
            {
                PaymentUrl = null,
                PaymentAuthority = null,
                PaymentTransactionId = order.PaymentTransactionId?.Value,
                IsPaid = true,
                PaymentMethodCode = Code
            });
        }

        var now = dateTimeProvider.UtcNow;
        var authority = $"FREE-{idempotencyKey:N}";
        var transaction = PaymentTransaction.Initiate(
            orderId,
            userId,
            authority,
            amount: 1m,
            "Wallet",
            now,
            description: $"سفارش رایگان {order.OrderNumber.Value}");

        transaction.MarkAsSuccess(
            refId: now.Ticks,
            now: now,
            fee: 0);

        await paymentTransactionRepository.AddAsync(transaction, ct);

        order.MarkAsPaid(transaction.Id);
        orderRepository.Update(order);

        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<CheckoutResultDto>.Success(orderResult with
        {
            PaymentUrl = null,
            PaymentAuthority = authority,
            PaymentTransactionId = transaction.Id.Value,
            IsPaid = true,
            PaymentMethodCode = Code
        });
    }
}