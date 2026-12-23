using System.Globalization;
using System.Text;
using System.Text.Json;
using Application.Tax.Contracts;
using Application.Tax.Features.Commands;
using Application.Tax.Features.Shared;
using Domain.Tax.Enums;
using Domain.Tax.ValueObjects;

namespace Infrastructure.Tax.QueryServices;

public sealed class TaxQueryService(DBContext context) : ITaxQueryService
{
    public async Task<IReadOnlyList<TaxCategoryDto>> GetCategoriesAsync(CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;

        var categories = await context.TaxCategories
            .AsNoTracking()
            .OrderBy(c => c.Name)
            .ToListAsync(ct);

        var rates = await context.TaxRates
            .AsNoTracking()
            .Where(r => r.EffectiveFrom <= now && (r.EffectiveTo == null || r.EffectiveTo > now))
            .ToListAsync(ct);

        return categories
            .Select(category =>
            {
                var rate = rates
                    .Where(r => r.TaxCategoryId == category.Id)
                    .OrderByDescending(r => r.EffectiveFrom)
                    .FirstOrDefault();

                return TaxMapper.ToDto(category, rate?.Percentage);
            })
            .ToList();
    }

    public async Task<IReadOnlyList<TaxRateDto>> GetRatesAsync(
        Guid? categoryId,
        CancellationToken ct = default)
    {
        var query = context.TaxRates.AsNoTracking();

        if (categoryId.HasValue)
        {
            var typedId = Domain.Tax.ValueObjects.TaxCategoryId.From(categoryId.Value);
            query = query.Where(r => r.TaxCategoryId == typedId);
        }

        var rates = await query
            .OrderByDescending(r => r.EffectiveFrom)
            .ToListAsync(ct);

        return rates.Select(TaxMapper.ToDto).ToList();
    }

    public async Task<IReadOnlyList<SellerIdentityDto>> GetSellerIdentitiesAsync(
        CancellationToken ct = default)
    {
        var identities = await context.SellerIdentities
            .AsNoTracking()
            .OrderBy(s => s.SellerKey)
            .ToListAsync(ct);

        return identities.Select(TaxMapper.ToDto).ToList();
    }

    public async Task<PaginatedResult<InvoiceListItemDto>> GetInvoicesAsync(
        string? type,
        string? status,
        Guid? orderId,
        int page,
        int pageSize,
        CancellationToken ct = default)
    {
        var query = context.Invoices.AsNoTracking();

        if (!string.IsNullOrWhiteSpace(type) && Enum.TryParse<InvoiceType>(type, true, out var parsedType))
            query = query.Where(i => i.Type == parsedType);

        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<InvoiceStatus>(status, true, out var parsedStatus))
            query = query.Where(i => i.Status == parsedStatus);

        if (orderId.HasValue)
            query = query.Where(i => i.OrderId == orderId.Value);

        var total = await query.CountAsync(ct);

        var invoices = await query
            .OrderByDescending(i => i.IssuedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        return PaginatedResult<InvoiceListItemDto>.Create(
            invoices.Select(TaxMapper.ToListItem).ToList(),
            total,
            page,
            pageSize);
    }

    public async Task<IReadOnlyList<InvoiceDto>> GetOrderInvoicesAsync(
        Guid orderId,
        CancellationToken ct = default)
    {
        var invoices = await context.Invoices
            .AsNoTracking()
            .Include(i => i.Lines)
            .Where(i => i.OrderId == orderId)
            .OrderBy(i => i.IssuedAt)
            .ToListAsync(ct);

        return invoices.Select(TaxMapper.ToDto).ToList();
    }

    public async Task<bool> IsOrderOwnedByAsync(
        Guid orderId,
        Guid? userId,
        CancellationToken ct = default)
    {
        if (userId is null)
            return false;

        return await context.Invoices
            .AsNoTracking()
            .AnyAsync(i => i.OrderId == orderId && i.BuyerUserId == userId.Value, ct);
    }

    public async Task<string?> ExportInvoiceAsync(Guid invoiceId, CancellationToken ct = default)
    {
        var invoice = await context.Invoices
            .AsNoTracking()
            .Include(i => i.Lines)
            .FirstOrDefaultAsync(i => i.Id == Domain.Tax.ValueObjects.InvoiceId.From(invoiceId), ct);

        if (invoice is null)
            return null;

        var payload = new
        {
            invoiceNumber = invoice.InvoiceNumber,
            type = invoice.Type.ToString(),
            issuedAt = invoice.IssuedAt,
            fiscalYear = invoice.FiscalYear,
            sequenceNumber = invoice.SequenceNumber,
            currency = invoice.Currency,
            seller = new
            {
                legalName = invoice.SellerLegalName,
                taxIdentifier = invoice.SellerTaxIdentifier,
                economicCode = invoice.SellerEconomicCode,
                address = invoice.SellerAddress,
                postalCode = invoice.SellerPostalCode,
                phoneNumber = invoice.SellerPhoneNumber
            },
            buyer = new
            {
                fullName = invoice.BuyerFullName,
                phoneNumber = invoice.BuyerPhoneNumber,
                address = invoice.BuyerAddress,
                postalCode = invoice.BuyerPostalCode
            },
            totals = new
            {
                subTotal = invoice.SubTotal,
                discountAmount = invoice.DiscountAmount,
                shippingCost = invoice.ShippingCost,
                shippingTaxAmount = invoice.ShippingTaxAmount,
                taxAmount = invoice.TaxAmount,
                totalAmount = invoice.TotalAmount
            },
            lines = invoice.Lines.Select(line => new
            {
                description = line.Description,
                sku = line.Sku,
                quantity = line.Quantity,
                unitPrice = line.UnitPrice,
                grossAmount = line.GrossAmount,
                discountAmount = line.DiscountAmount,
                taxableAmount = line.TaxableAmount,
                taxPercentage = line.TaxPercentage,
                taxAmount = line.TaxAmount,
                netAmount = line.NetAmount,
                taxCategoryName = line.TaxCategoryName
            })
        };

        var options = new JsonSerializerOptions { WriteIndented = true };
        var json = JsonSerializer.Serialize(payload, options);

        var header = new StringBuilder();
        header.AppendLine("# Ledka structured tax export (manual submission)");
        header.AppendLine(string.Create(CultureInfo.InvariantCulture, $"# invoice={invoice.InvoiceNumber} type={invoice.Type}"));
        header.Append(json);

        return header.ToString();
    }
}
