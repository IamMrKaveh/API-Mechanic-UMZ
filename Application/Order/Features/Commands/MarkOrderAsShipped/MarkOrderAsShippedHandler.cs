using Application.Risk.Contracts;
using Domain.Order.Interfaces;
using Domain.Order.ValueObjects;

namespace Application.Order.Features.Commands.MarkOrderAsShipped;

public class MarkOrderAsShippedHandler(
    IOrderRepository orderRepository,
    IOrderRiskService riskService)
    : ICommandHandler<MarkOrderAsShippedCommand>
{
    public async Task<ServiceResult> Handle(MarkOrderAsShippedCommand request, CancellationToken ct)
    {
        var orderId = OrderId.From(request.OrderId);
        var orderResult = await (orderRepository.FindByIdAsync(orderId, ct)).OrNotFoundAsync("سفارش یافت نشد.");
        if (orderResult.IsFailure) return orderResult.Error;
        var order = orderResult.Value;

        byte[]? rowVersion = null;
        if (!string.IsNullOrEmpty(request.RowVersion))
        {
            try
            {
                rowVersion = Convert.FromBase64String(request.RowVersion);
            }
            catch (FormatException)
            {
                return ServiceResult.Validation("If-Match نامعتبر است.");
            }
        }

        if (await riskService.IsFulfillmentHeldAsync(order.Id.Value, ct))
            return ServiceResult.Failure(
                "این سفارش به دلیل بازبینی ریسک در انتظار بررسی است و قابل ارسال نیست.",
                ErrorType.BusinessRule);

        try
        {
            order.MarkAsShipped();
            orderRepository.Update(order, rowVersion);
            return ServiceResult.Success();
        }
        catch (DomainException ex)
        {
            return ServiceResult.Failure(ex.Message, ErrorType.BusinessRule);
        }
        catch (ConcurrencyException)
        {
            return ServiceResult.Conflict("این سفارش توسط کاربر دیگری تغییر کرده است.");
        }
    }
}
