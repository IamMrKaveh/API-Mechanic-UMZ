using Application.Common.Interfaces;
using Application.Payment.Contracts;
using System.Globalization;
using Application.Payment.Features.Shared;
using Domain.Wallet.Enums;
using Domain.Wallet.Interfaces;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Wallet.Features.Commands.CompleteWalletTopUp;

public sealed class CompleteWalletTopUpHandler(
    IWalletTopUpRepository topUpRepository,
    IWalletRepository walletRepository,
    IWalletLedgerRepository ledgerRepository,
    IPaymentGatewayFactory gatewayFactory,
    IDateTimeProvider dateTimeProvider,
    IAuditService auditService)
    : ICommandHandler<CompleteWalletTopUpCommand, CompleteWalletTopUpResult>
{
    public async Task<ServiceResult<CompleteWalletTopUpResult>> Handle(
        CompleteWalletTopUpCommand request,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Authority))
        {
            return ServiceResult<CompleteWalletTopUpResult>.Success(
                new CompleteWalletTopUpResult(null, false, "invalid",
                    "پارامترهای بازگشتی از درگاه معتبر نیستند."));
        }

        var topUp = await topUpRepository.GetByAuthorityAsync(request.Authority, ct);
        if (topUp is null)
        {
            return ServiceResult<CompleteWalletTopUpResult>.Success(
                new CompleteWalletTopUpResult(null, false, "not_found",
                    "درخواست شارژ یافت نشد."));
        }

        if (topUp.Status != WalletTopUpStatus.Pending)
        {
            var isSuccessAlready = topUp.Status == WalletTopUpStatus.Succeeded;
            return ServiceResult<CompleteWalletTopUpResult>.Success(
                new CompleteWalletTopUpResult(
                    topUp.Id.Value,
                    isSuccessAlready,
                    topUp.Status.ToString().ToLowerInvariant(),
                    topUp.FailureReason,
                    topUp.Amount.Amount,
                    topUp.GatewayRefId));
        }

        var now = dateTimeProvider.UtcNow;
        try
        {
            if (!string.Equals(request.Status, "OK", StringComparison.OrdinalIgnoreCase))
            {
                topUp.MarkCancelled("پرداخت توسط کاربر لغو شد.", now);
                topUpRepository.Update(topUp);
                return ServiceResult<CompleteWalletTopUpResult>.Success(
                    new CompleteWalletTopUpResult(topUp.Id.Value, false, "cancelled",
                        topUp.FailureReason, topUp.Amount.Amount));
            }

            IPaymentGateway gateway;
            try
            {
                gateway = gatewayFactory.GetGateway(topUp.Gateway);
            }
            catch (InvalidOperationException ex)
            {
                topUp.MarkFailed(ex.Message, now);
                topUpRepository.Update(topUp);
                return ServiceResult<CompleteWalletTopUpResult>.Success(
                    new CompleteWalletTopUpResult(topUp.Id.Value, false, "failed",
                        ex.Message, topUp.Amount.Amount));
            }

            PaymentVerificationResult verifyValue;
            try
            {
                verifyValue = await gateway.VerifyAsync(request.Authority, topUp.Amount, ct);
            }
            catch (ExternalServiceException ex)
            {
                topUp.MarkFailed(ex.Message, now);
                topUpRepository.Update(topUp);
                return ServiceResult<CompleteWalletTopUpResult>.Success(
                    new CompleteWalletTopUpResult(topUp.Id.Value, false, "failed",
                        ex.Message, topUp.Amount.Amount));
            }

            if (!verifyValue.IsVerified)
            {
                const string reason = "تأیید تراکنش با شکست مواجه شد.";
                topUp.MarkFailed(reason, now);
                topUpRepository.Update(topUp);
                return ServiceResult<CompleteWalletTopUpResult>.Success(
                    new CompleteWalletTopUpResult(topUp.Id.Value, false, "failed",
                        reason, topUp.Amount.Amount));
            }

            if (verifyValue.RefId is not > 0)
            {
                const string reason = "درگاه تراکنش را موفق اعلام کرده، اما شناسه مرجع معتبری ارائه نکرده است. بررسی دستی لازم است.";
                await auditService.LogWarningAsync(
                    $"Wallet top-up {topUp.Id.Value} requires manual review: gateway returned success without a valid RefId.", ct);
                return ServiceResult<CompleteWalletTopUpResult>.Failure(reason, ErrorType.ExternalService);
            }

            var refId = verifyValue.RefId.Value.ToString(CultureInfo.InvariantCulture);
            topUp.MarkSucceeded(refId, now);

            var wallet = await walletRepository.GetByUserIdForUpdateAsync(topUp.UserId, ct);
            if (wallet is null)
            {
                wallet = Domain.Wallet.Aggregates.Wallet.Create(topUp.UserId, now);
                await walletRepository.AddAsync(wallet, ct);
            }

            // The ledger entry is written in the same transaction as the
            // balance change.
            var ledgerEntry = wallet.CreditWithLedger(
                topUp.Amount,
                $"شارژ کیف پول - شماره پیگیری: {refId}",
                topUp.Id.Value.ToString(),
                now,
                $"topup-credit:{topUp.Id.Value}");

            await ledgerRepository.AddAsync(ledgerEntry, ct);

            topUpRepository.Update(topUp);
            walletRepository.Update(wallet);

            await auditService.LogSystemEventAsync(
                "WalletTopUpSucceeded",
                $"TopUpId={topUp.Id.Value}, Amount={topUp.Amount.Amount}, RefId={refId}",
                ct);

            return ServiceResult<CompleteWalletTopUpResult>.Success(
                new CompleteWalletTopUpResult(
                    topUp.Id.Value,
                    true,
                    "succeeded",
                    null,
                    topUp.Amount.Amount,
                    refId));
        }
        catch (DomainException ex)
        {
            return ServiceResult<CompleteWalletTopUpResult>.Failure(ex.Message, ErrorType.BusinessRule);
        }
    }
}
