using Application.Risk.Contracts;
using Application.Risk.Features.Shared;
using Application.Risk.Options;
using Domain.Order.ValueObjects;
using Domain.Payment.ValueObjects;
using Microsoft.Extensions.Options;

namespace Infrastructure.Risk.QueryServices;

public sealed class RiskSignalReader(
    DBContext context,
    IOptions<RiskScoringOptions> options) : IRiskSignalReader
{
    private static readonly OrderStatusValue[] PaidStatuses =
    {
        OrderStatusValue.Paid,
        OrderStatusValue.Processing,
        OrderStatusValue.Shipped,
        OrderStatusValue.Delivered
    };

    private readonly RiskScoringOptions _options = options.Value;

    public async Task<OrderRiskSignalsDto?> ReadAsync(Guid orderId, CancellationToken ct = default)
    {
        var orderKey = OrderId.From(orderId);
        var order = await context.Orders
            .AsNoTracking()
            .Where(o => o.Id == orderKey)
            .Select(o => new
            {
                o.Id,
                o.UserId,
                o.OrderNumber,
                FinalAmount = o.FinalAmount.Amount,
                o.CreatedAt,
                o.IpHash,
                o.UserAgentHash,
                Province = o.DeliveryAddress.Province,
                City = o.DeliveryAddress.City,
                Street = o.DeliveryAddress.Street,
                PostalCode = o.DeliveryAddress.PostalCode,
                ItemsCount = o.OrderItems.Count
            })
            .FirstOrDefaultAsync(ct);

        if (order is null)
            return null;

        var accountCreatedAt = await context.Users
            .AsNoTracking()
            .Where(u => u.Id == order.UserId)
            .Select(u => (DateTime?)u.CreatedAt)
            .FirstOrDefaultAsync(ct);

        var priorOrders = await context.Orders
            .AsNoTracking()
            .Where(o => o.UserId == order.UserId && o.Id != order.Id && o.CreatedAt < order.CreatedAt)
            .OrderByDescending(o => o.CreatedAt)
            .Select(o => new
            {
                o.Status,
                FinalAmount = o.FinalAmount.Amount,
                Province = o.DeliveryAddress.Province,
                City = o.DeliveryAddress.City,
                Street = o.DeliveryAddress.Street,
                PostalCode = o.DeliveryAddress.PostalCode
            })
            .ToListAsync(ct);

        var previous = priorOrders.FirstOrDefault();
        var addressChanged = previous is not null &&
            (previous.Province != order.Province ||
             previous.City != order.City ||
             previous.Street != order.Street ||
             previous.PostalCode != order.PostalCode);

        var paidPriorAmounts = priorOrders
            .Where(o => PaidStatuses.Contains(o.Status))
            .Select(o => o.FinalAmount)
            .ToList();

        var velocityStart = order.CreatedAt.AddHours(-Math.Max(_options.VelocityWindowHours, 1));
        var ordersInVelocityWindow = await context.Orders
            .AsNoTracking()
            .CountAsync(
                o => o.UserId == order.UserId &&
                    o.CreatedAt >= velocityStart &&
                    o.CreatedAt <= order.CreatedAt,
                ct);

        var paymentStart = order.CreatedAt.AddDays(-Math.Max(_options.PaymentFailureWindowDays, 1));
        var failedPaymentCount = await context.PaymentTransactions
            .AsNoTracking()
            .CountAsync(
                p => p.UserId == order.UserId &&
                    p.Status == PaymentStatus.Failed &&
                    p.CreatedAt >= paymentStart &&
                    p.CreatedAt <= order.CreatedAt,
                ct);

        var sameIpOrders = 0;
        var sameIpDistinctUsers = 0;
        if (!string.IsNullOrWhiteSpace(order.IpHash))
        {
            var ipHash = order.IpHash;
            var ipStart = order.CreatedAt.AddHours(-Math.Max(_options.SharedIpWindowHours, 1));
            var ipUserIds = await context.Orders
                .AsNoTracking()
                .Where(o => o.IpHash == ipHash &&
                    o.CreatedAt >= ipStart &&
                    o.CreatedAt <= order.CreatedAt)
                .Select(o => o.UserId)
                .ToListAsync(ct);

            sameIpOrders = ipUserIds.Count;
            sameIpDistinctUsers = ipUserIds.Select(id => id.Value).Distinct().Count();
        }

        return new OrderRiskSignalsDto
        {
            OrderId = order.Id.Value,
            UserId = order.UserId.Value,
            OrderNumber = order.OrderNumber.Value,
            OrderAmount = order.FinalAmount,
            ItemsCount = order.ItemsCount,
            OrderCreatedAt = order.CreatedAt,
            AccountCreatedAt = accountCreatedAt,
            PriorOrderCount = priorOrders.Count,
            OrdersInVelocityWindow = ordersInVelocityWindow,
            FailedPaymentCount = failedPaymentCount,
            AddressChanged = addressChanged,
            SameIpDistinctUsersInWindow = sameIpDistinctUsers,
            SameIpOrdersInWindow = sameIpOrders,
            HasUserAgent = !string.IsNullOrWhiteSpace(order.UserAgentHash),
            PreviousOrdersAverageAmount = paidPriorAmounts.Count > 0
                ? Math.Round(paidPriorAmounts.Average(), 2, MidpointRounding.AwayFromZero)
                : null
        };
    }
}
