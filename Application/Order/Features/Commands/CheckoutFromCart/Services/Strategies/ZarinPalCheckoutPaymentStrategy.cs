using Application.Order.Features.Commands.CheckoutFromCart.Interfaces;
using Application.Order.Features.Shared;
using Application.Payment.Contracts;
using Application.Payment.Features.Shared;
using Domain.Order.Exceptions;
using Domain.Order.Interfaces;
using Domain.Order.ValueObjects;
using Domain.Payment.Aggregates;
using Domain.Payment.Interfaces;
using Domain.Payment.ValueObjects;
using Domain.User.ValueObjects;
using SharedKernel.Abstractions.Interfaces;
using SharedKernel.Exceptions;

namespace Application.Order.Features.Commands.CheckoutFromCart.Services.Strategies;

public sealed class ZarinPalCheckoutPaymentStrategy(
    IPaymentService paymentService,
    IOrderRepository orderRepository,
    IPaymentTransactionRepository paymentTransactionRepository,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider) : ICheckoutPaymentStrategy
{
    public string Code => PaymentMethodCode.Zarinpal;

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
        if (finalAmount.Amount <= 0)
            return await SettleFreeOrderAsync(orderResult, orderId, userId, idempotencyKey, ct);

        var ip = IpAddress.Create(string.IsNullOrWhiteSpace(ipAddress) ? "0.0.0.0" : ipAddress);

        PaymentInitiationResult initResult;
        try
        {
            initResult = await paymentService.InitiatePaymentGatewayAsync(
                orderId, finalAmount, ip, userId, gatewayName: Code, ct);
        }
        catch (OrderNotFoundException ex)
        {
            return ServiceResult<CheckoutResultDto>.NotFound(ex.Message);
        }
        catch (OrderAlreadyPaidException ex)
        {
            return ServiceResult<CheckoutResultDto>.Conflict(ex.Message);
        }
        catch (PermanentGatewayException ex)
        {
            return GatewayFailure(
                Error.BusinessRule(ex.ErrorCode ?? ErrorCode.BusinessRule, ex.Message));
        }
        catch (ExternalServiceException ex)
        {
            return GatewayFailure(Error.ExternalService(ex.Message));
        }

        try
        {
            return await unitOfWork.ExecuteTransactionAsync(async cancellationToken =>
            {
                var completed = await paymentService.CompletePaymentInitiationAsync(
                    orderId, userId, finalAmount, Code, initResult, cancellationToken);

                return ServiceResult<CheckoutResultDto>.Success(orderResult with
                {
                    PaymentUrl = completed.PaymentUrl,
                    PaymentAuthority = completed.Authority,
                    PaymentTransactionId = completed.TransactionId,
                    IsPaid = false,
                    PaymentMethodCode = Code
                });
            }, result => result.IsSuccess, ct);
        }
        catch (OrderNotFoundException ex)
        {
            return ServiceResult<CheckoutResultDto>.NotFound(ex.Message);
        }
        catch (OrderAlreadyPaidException ex)
        {
            return ServiceResult<CheckoutResultDto>.Conflict(ex.Message);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            var metadata = new Dictionary<string, object?>
            {
                [CheckoutPaymentFailureMetadata.CompensationRequired] = "true",
                [CheckoutPaymentFailureMetadata.Authority] = initResult.Authority,
                [CheckoutPaymentFailureMetadata.PaymentUrl] = initResult.PaymentUrl,
                [CheckoutPaymentFailureMetadata.TransactionId] = initResult.TransactionId.ToString("N")
            };

            return ServiceResult<CheckoutResultDto>.Failure(
                Error.Infrastructure("ثبت اطلاعات پرداخت تکمیل نشد. تراکنش برای بررسی و تطبیق ثبت می‌شود.")
                    .WithMetadata(metadata));
        }
    }

    private static ServiceResult<CheckoutResultDto> GatewayFailure(Error error)
    {
        var metadata = new Dictionary<string, object?>
        {
            [CheckoutPaymentFailureMetadata.CompensationRequired] = "true"
        };

        return ServiceResult<CheckoutResultDto>.Failure(error.WithMetadata(metadata));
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
            return ServiceResult<CheckoutResultDto>.Success(orderResult with
            {
                PaymentTransactionId = order.PaymentTransactionId?.Value,
                IsPaid = true,
                PaymentMethodCode = Code
            });
        }

        var authority = $"FREE-ZP-{idempotencyKey:N}";
        var transaction = PaymentTransaction.Initiate(
            orderId,
            userId,
            authority,
            amount: 1m,
            "Zarinpal",
            dateTimeProvider.UtcNow,
            description: $"سفارش رایگان {order.OrderNumber.Value}");

        transaction.MarkAsSuccess(
            refId: DateTime.UtcNow.Ticks,
            now: dateTimeProvider.UtcNow,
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
