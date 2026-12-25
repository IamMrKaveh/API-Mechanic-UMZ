using Application.Assistant.Contracts;

namespace Infrastructure.Assistant.QueryServices;

public sealed class AssistantProductQueryService(DBContext context) : IAssistantProductQueryService
{
    public async Task<IReadOnlyList<AssistantProductInfo>> SearchPublicAsync(
        string query,
        int limit,
        CancellationToken ct = default)
    {
        var pattern = query.Trim().ToLowerInvariant();
        var take = limit < 1 ? 5 : Math.Min(limit, 50);

        var rows = await context.Products
            .AsNoTracking()
            .Where(p => p.IsActive && !p.IsDeleted
                && (p.Name.Value.ToLower().Contains(pattern)
                    || p.Description.ToLower().Contains(pattern)))
            .OrderByDescending(p => p.UpdatedAt)
            .Take(take)
            .Select(p => new
            {
                Id = p.Id.Value,
                Name = p.Name.Value,
                Slug = p.Slug.Value,
                p.Description,
                Price = p.Variants
                    .Where(v => v.IsActive && !v.IsDeleted)
                    .Min(v => (decimal?)v.SellingPrice.Amount) ?? 0m
            })
            .ToListAsync(ct);

        return rows
            .Select(p => new AssistantProductInfo(p.Id, p.Name, p.Slug, p.Description, p.Price))
            .ToList();
    }

    public async Task<IReadOnlyList<AssistantProductInfo>> ListPublicForIndexAsync(
        int limit,
        CancellationToken ct = default)
    {
        var take = limit < 1 ? 500 : Math.Min(limit, 2_000);

        var rows = await context.Products
            .AsNoTracking()
            .Where(p => p.IsActive && !p.IsDeleted)
            .OrderByDescending(p => p.UpdatedAt)
            .Take(take)
            .Select(p => new
            {
                Id = p.Id.Value,
                Name = p.Name.Value,
                Slug = p.Slug.Value,
                p.Description,
                Price = p.Variants
                    .Where(v => v.IsActive && !v.IsDeleted)
                    .Min(v => (decimal?)v.SellingPrice.Amount) ?? 0m
            })
            .ToListAsync(ct);

        return rows
            .Select(p => new AssistantProductInfo(p.Id, p.Name, p.Slug, p.Description, p.Price))
            .ToList();
    }
}
