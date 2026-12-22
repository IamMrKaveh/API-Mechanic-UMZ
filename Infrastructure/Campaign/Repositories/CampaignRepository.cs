using Domain.Campaign.Entities;
using Domain.Campaign.Enums;
using Domain.Campaign.Interfaces;
using Domain.Campaign.ValueObjects;
using Domain.Variant.ValueObjects;
using CampaignEntity = Domain.Campaign.Aggregates.Campaign;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Campaign.Repositories;

public sealed class CampaignRepository(DBContext context) : ICampaignRepository
{
    public Task<CampaignEntity?> GetByIdAsync(CampaignId id, CancellationToken ct = default)
        => context.Campaigns
            .Include(c => c.Targets)
            .Include(c => c.Quotas)
            .FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<IReadOnlyList<CampaignEntity>> ListAsync(CancellationToken ct = default)
        => await context.Campaigns
            .Include(c => c.Targets)
            .Include(c => c.Quotas)
            .OrderByDescending(c => c.Priority)
            .ThenBy(c => c.StartAt)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<CampaignEntity>> ListActiveAsync(DateTime now, CancellationToken ct = default)
        => await context.Campaigns
            .Include(c => c.Targets)
            .Include(c => c.Quotas)
            .Where(c => (c.Status == CampaignStatus.Active || c.Status == CampaignStatus.Scheduled)
                && c.StartAt <= now
                && c.EndAt > now)
            .OrderByDescending(c => c.Priority)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<CampaignEntity>> ListDueToStartAsync(DateTime now, CancellationToken ct = default)
        => await context.Campaigns
            .Where(c => c.Status == CampaignStatus.Scheduled && c.StartAt <= now && c.EndAt > now)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<CampaignEntity>> ListDueToEndAsync(DateTime now, CancellationToken ct = default)
        => await context.Campaigns
            .Where(c => (c.Status == CampaignStatus.Active || c.Status == CampaignStatus.Scheduled)
                && c.EndAt <= now)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<VariantCampaignContext>> GetVariantContextsAsync(
        IReadOnlyCollection<VariantId> variantIds,
        CancellationToken ct = default)
    {
        var ids = variantIds.ToList();

        var rows = await context.ProductVariants
            .Where(v => ids.Contains(v.Id))
            .Select(v => new
            {
                VariantId = v.Id,
                v.ProductId,
                CategoryId = v.Product.CategoryId,
                SellingPrice = v.SellingPrice.Amount
            })
            .ToListAsync(ct);

        return rows
            .Select(r => new VariantCampaignContext(
                r.VariantId,
                r.ProductId.Value,
                r.CategoryId.Value,
                r.SellingPrice))
            .ToList();
    }

    public async Task<int> GetUserClaimedQuantityAsync(
        CampaignId campaignId,
        Guid userId,
        CancellationToken ct = default)
        => await context.CampaignClaims
            .Where(c => c.CampaignId == campaignId
                && c.UserId == userId
                && c.ReleasedAt == null)
            .SumAsync(c => (int?)c.Quantity, ct) ?? 0;

    public async Task<bool> TryClaimQuotaAsync(
        CampaignId campaignId,
        VariantId variantId,
        int quantity,
        CancellationToken ct = default)
    {
        var affected = await context.CampaignQuotas
            .Where(q => q.CampaignId == campaignId
                && q.VariantId == variantId
                && q.Claimed + quantity <= q.Quota)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(q => q.Claimed, q => q.Claimed + quantity),
                ct);

        return affected == 1;
    }

    public async Task<IReadOnlyList<CampaignClaim>> ListClaimsByOrderAsync(
        Guid orderId,
        CancellationToken ct = default)
        => await context.CampaignClaims
            .Where(c => c.OrderId == orderId && c.ReleasedAt == null)
            .ToListAsync(ct);

    public async Task AddAsync(CampaignEntity campaign, CancellationToken ct = default)
        => await context.Campaigns.AddAsync(campaign, ct);

    public async Task AddClaimAsync(CampaignClaim claim, CancellationToken ct = default)
        => await context.CampaignClaims.AddAsync(claim, ct);

    public async Task<bool> TryReleaseQuotaAsync(CampaignClaim claim, DateTime now, CancellationToken ct = default)
    {
        var released = await context.CampaignClaims
            .Where(c => c.Id == claim.Id && c.ReleasedAt == null)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(c => c.ReleasedAt, now),
                ct);

        if (released != 1)
            return false;

        await context.CampaignQuotas
            .Where(q => q.CampaignId == claim.CampaignId && q.VariantId == claim.VariantId)
            .ExecuteUpdateAsync(
                setters => setters.SetProperty(q => q.Claimed, q => q.Claimed - claim.Quantity),
                ct);

        return true;
    }

    public void Update(CampaignEntity campaign)
        => context.Campaigns.Update(campaign);
}
