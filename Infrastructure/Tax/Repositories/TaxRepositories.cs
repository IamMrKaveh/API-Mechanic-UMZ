using Domain.Tax.Aggregates;
using Domain.Tax.Entities;
using Domain.Tax.Interfaces;
using Domain.Tax.ValueObjects;

namespace Infrastructure.Tax.Repositories;

public sealed class TaxRepository(DBContext context) : ITaxRepository
{
    public async Task<IReadOnlyList<TaxCategory>> ListCategoriesAsync(CancellationToken ct = default)
        => await context.TaxCategories
            .OrderBy(c => c.Name)
            .ToListAsync(ct);

    public Task<TaxCategory?> GetCategoryByIdAsync(TaxCategoryId id, CancellationToken ct = default)
        => context.TaxCategories.FirstOrDefaultAsync(c => c.Id == id, ct);

    public Task<TaxCategory?> GetDefaultCategoryAsync(CancellationToken ct = default)
        => context.TaxCategories
            .Where(c => c.IsDefault && c.IsActive)
            .OrderBy(c => c.Name)
            .FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<TaxRate>> ListRatesAsync(
        TaxCategoryId? categoryId,
        CancellationToken ct = default)
    {
        var query = context.TaxRates.AsQueryable();

        if (categoryId is not null)
            query = query.Where(r => r.TaxCategoryId == categoryId);

        return await query
            .OrderByDescending(r => r.EffectiveFrom)
            .ToListAsync(ct);
    }

    public Task<TaxRate?> GetEffectiveRateAsync(
        TaxCategoryId categoryId,
        DateTime moment,
        CancellationToken ct = default)
        => context.TaxRates
            .Where(r => r.TaxCategoryId == categoryId
                && r.EffectiveFrom <= moment
                && (r.EffectiveTo == null || r.EffectiveTo > moment))
            .OrderByDescending(r => r.EffectiveFrom)
            .FirstOrDefaultAsync(ct);

    public async Task AddCategoryAsync(TaxCategory category, CancellationToken ct = default)
        => await context.TaxCategories.AddAsync(category, ct);

    public async Task AddRateAsync(TaxRate rate, CancellationToken ct = default)
        => await context.TaxRates.AddAsync(rate, ct);

    public void UpdateCategory(TaxCategory category)
        => context.TaxCategories.Update(category);

    public Task<SellerIdentity?> GetSellerIdentityAsync(string sellerKey, CancellationToken ct = default)
        => context.SellerIdentities.FirstOrDefaultAsync(s => s.SellerKey == sellerKey, ct);

    public async Task AddSellerIdentityAsync(SellerIdentity identity, CancellationToken ct = default)
        => await context.SellerIdentities.AddAsync(identity, ct);

    public void UpdateSellerIdentity(SellerIdentity identity)
        => context.SellerIdentities.Update(identity);
}

public sealed class InvoiceRepository(DBContext context) : IInvoiceRepository
{
    public Task<Invoice?> GetByIdWithLinesAsync(InvoiceId id, CancellationToken ct = default)
        => context.Invoices
            .Include(i => i.Lines)
            .FirstOrDefaultAsync(i => i.Id == id, ct);

    public Task<Invoice?> GetByOrderIdAsync(Guid orderId, CancellationToken ct = default)
        => context.Invoices
            .Include(i => i.Lines)
            .Where(i => i.OrderId == orderId && i.Type == Domain.Tax.Enums.InvoiceType.Invoice)
            .OrderByDescending(i => i.IssuedAt)
            .FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<Invoice>> ListCreditNotesAsync(
        InvoiceId originalInvoiceId,
        CancellationToken ct = default)
        => await context.Invoices
            .Include(i => i.Lines)
            .Where(i => i.OriginalInvoiceId == originalInvoiceId)
            .OrderBy(i => i.IssuedAt)
            .ToListAsync(ct);

    public async Task AddAsync(Invoice invoice, CancellationToken ct = default)
        => await context.Invoices.AddAsync(invoice, ct);

    public void Update(Invoice invoice)
        => context.Invoices.Update(invoice);

    public async Task<long> AllocateNextNumberAsync(
        string sellerKey,
        int fiscalYear,
        CancellationToken ct = default)
    {
        var sequenceId = InvoiceSequenceId.NewId().Value;

        await context.Database.ExecuteSqlAsync($"""
            INSERT INTO "InvoiceSequences" ("Id", "SellerKey", "FiscalYear", "LastNumber")
            VALUES ({sequenceId}, {sellerKey}, {fiscalYear}, 0)
            ON CONFLICT ("SellerKey", "FiscalYear") DO NOTHING
            """, ct);

        var sequence = await context.InvoiceSequences
            .FromSql($"""
                SELECT * FROM "InvoiceSequences"
                WHERE "SellerKey" = {sellerKey} AND "FiscalYear" = {fiscalYear}
                FOR UPDATE
                """)
            .SingleAsync(ct);

        var next = sequence.Next();
        await context.SaveChangesAsync(ct);
        return next;
    }
}
