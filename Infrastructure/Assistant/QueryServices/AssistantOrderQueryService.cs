using Application.Assistant.Contracts;
using Domain.Order.ValueObjects;
using Domain.User.ValueObjects;

namespace Infrastructure.Assistant.QueryServices;

public sealed class AssistantOrderQueryService(DBContext context) : IAssistantOrderQueryService
{
    public async Task<IReadOnlyList<AssistantOrderInfo>> GetRecentOrdersAsync(
        Guid userId,
        int limit,
        CancellationToken ct = default)
    {
        var userKey = UserId.From(userId);
        var take = limit < 1 ? 5 : Math.Min(limit, 20);

        var rows = await context.Orders
            .AsNoTracking()
            .Where(o => o.UserId == userKey && !o.IsDeleted)
            .OrderByDescending(o => o.CreatedAt)
            .Take(take)
            .Select(o => new
            {
                Id = o.Id.Value,
                OrderNumber = o.OrderNumber.Value,
                o.Status,
                FinalAmount = o.FinalAmount.Amount,
                ItemCount = o.OrderItems.Count,
                o.CreatedAt
            })
            .ToListAsync(ct);

        return rows
            .Select(o => new AssistantOrderInfo(
                o.Id,
                o.OrderNumber,
                o.Status.Value,
                o.Status.DisplayName,
                o.FinalAmount,
                o.ItemCount,
                o.CreatedAt))
            .ToList();
    }

    public async Task<AssistantOrderInfo?> FindOrderAsync(
        Guid userId,
        string identifier,
        CancellationToken ct = default)
    {
        var trimmed = identifier?.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
            return null;

        var userKey = UserId.From(userId);
        var query = context.Orders
            .AsNoTracking()
            .Where(o => o.UserId == userKey && !o.IsDeleted);

        if (Guid.TryParse(trimmed, out var orderGuid))
        {
            var orderId = OrderId.From(orderGuid);
            query = query.Where(o => o.Id == orderId);
        }
        else
        {
            var orderNumber = OrderNumber.Create(trimmed);
            query = query.Where(o => o.OrderNumber == orderNumber);
        }

        var row = await query
            .Select(o => new
            {
                Id = o.Id.Value,
                OrderNumber = o.OrderNumber.Value,
                o.Status,
                FinalAmount = o.FinalAmount.Amount,
                ItemCount = o.OrderItems.Count,
                o.CreatedAt
            })
            .FirstOrDefaultAsync(ct);

        if (row is null)
            return null;

        return new AssistantOrderInfo(
            row.Id,
            row.OrderNumber,
            row.Status.Value,
            row.Status.DisplayName,
            row.FinalAmount,
            row.ItemCount,
            row.CreatedAt);
    }
}
