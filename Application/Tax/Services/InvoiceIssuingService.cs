using Application.Tax.Contracts;
using Application.Tax.Options;
using Domain.Order.Aggregates;
using Domain.Order.Interfaces;
using Domain.Tax.Aggregates;
using Domain.Tax.Interfaces;
using Domain.Tax.Services;
using Domain.Tax.ValueObjects;
using Microsoft.Extensions.Options;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Tax.Services;

public sealed record IssueInvoiceResult(bool Issued, string? Reason);

public interface IInvoiceIssuingService
{
    Task<IssueInvoiceResult> IssueForOrderAsync(Guid orderId, CancellationToken ct = default);

    Task<IssueInvoiceResult> IssueCreditNoteAsync(
        Guid orderId,
        string reason,
        CancellationToken ct = default);
}

public sealed class InvoiceIssuingService(
    IOrderRepository orderRepository,
    IInvoiceRepository invoiceRepository,
    ITaxRepository taxRepository,
    ITaxResolutionService taxResolutionService,
    IUnitOfWork unitOfWork,
    IDateTimeProvider dateTimeProvider,
    IOptions<TaxOptions> options) : IInvoiceIssuingService
{
    private readonly TaxOptions _options = options.Value;

    public async Task<IssueInvoiceResult> IssueForOrderAsync(Guid orderId, CancellationToken ct = default)
    {
        var order = await orderRepository.FindByIdAsync(Domain.Order.ValueObjects.OrderId.From(orderId), ct);
        if (order is null)
            return new IssueInvoiceResult(false, "سفارش یافت نشد.");

        if (!order.IsPaid)
            return new IssueInvoiceResult(false, "تنها برای سفارش پرداخت‌شده فاکتور صادر می‌شود.");

        var existing = await invoiceRepository.GetByOrderIdAsync(orderId, ct);
        if (existing is not null)
            return new IssueInvoiceResult(true, null);

        var seller = await taxRepository.GetSellerIdentityAsync(_options.DefaultSellerKey, ct);
        if (seller is null || !seller.IsActive)
            return new IssueInvoiceResult(false, "هویت فروشنده ثبت نشده است.");

        var now = dateTimeProvider.UtcNow;
        var fiscalYear = ResolveFiscalYear(now);

        await unitOfWork.ExecuteTransactionAsync(
            async cancellationToken =>
            {
                var recheck = await invoiceRepository.GetByOrderIdAsync(orderId, cancellationToken);
                if (recheck is not null)
                    return true;

                var sequenceNumber = await invoiceRepository.AllocateNextNumberAsync(
                    seller.SellerKey,
                    fiscalYear,
                    cancellationToken);

                var lines = BuildLines(order, order.DiscountAmount.Amount);
                var shippingTax = await taxResolutionService.ResolveShippingTaxAsync(
                    order.ShippingCost.Amount,
                    now,
                    cancellationToken);

                var invoice = Invoice.Issue(
                    InvoiceId.NewId(),
                    seller.SellerKey,
                    fiscalYear,
                    sequenceNumber,
                    order.Id.Value,
                    new InvoiceSellerSnapshot(
                        seller.LegalName,
                        seller.TaxIdentifier,
                        seller.EconomicCode,
                        seller.Address,
                        seller.PostalCode,
                        seller.PhoneNumber),
                    new InvoiceBuyerSnapshot(
                        order.UserId.Value,
                        order.ReceiverInfo.FullName,
                        order.ReceiverInfo.PhoneNumber,
                        order.DeliveryAddress.ToString(),
                        order.DeliveryAddress.PostalCode),
                    lines,
                    order.ShippingCost.Amount,
                    shippingTax,
                    order.FinalAmount.Currency,
                    now);

                await invoiceRepository.AddAsync(invoice, cancellationToken);
                await unitOfWork.SaveChangesAsync(cancellationToken);
                return true;
            },
            committed => committed,
            ct);

        return new IssueInvoiceResult(true, null);
    }

    public async Task<IssueInvoiceResult> IssueCreditNoteAsync(
        Guid orderId,
        string reason,
        CancellationToken ct = default)
    {
        var original = await invoiceRepository.GetByOrderIdAsync(orderId, ct);
        if (original is null)
            return new IssueInvoiceResult(false, "فاکتور اصلی برای این سفارش یافت نشد.");

        var existing = await invoiceRepository.ListCreditNotesAsync(original.Id, ct);
        if (existing.Count > 0)
            return new IssueInvoiceResult(true, null);

        var now = dateTimeProvider.UtcNow;

        await unitOfWork.ExecuteTransactionAsync(
            async cancellationToken =>
            {
                var recheck = await invoiceRepository.ListCreditNotesAsync(original.Id, cancellationToken);
                if (recheck.Count > 0)
                    return true;

                var sequenceNumber = await invoiceRepository.AllocateNextNumberAsync(
                    original.SellerKey,
                    original.FiscalYear,
                    cancellationToken);

                var lines = original.Lines
                    .Select(line => new InvoiceLineInput(
                        line.OrderItemId,
                        line.Description,
                        line.Sku,
                        line.Quantity,
                        line.UnitPrice,
                        line.GrossAmount,
                        line.DiscountAmount,
                        line.TaxableAmount,
                        line.TaxPercentage,
                        line.TaxAmount,
                        line.NetAmount,
                        line.TaxCategoryName))
                    .ToList();

                var creditNote = Invoice.IssueCreditNote(
                    InvoiceId.NewId(),
                    original,
                    reason,
                    sequenceNumber,
                    lines,
                    original.ShippingCost,
                    original.ShippingTaxAmount,
                    now);

                await invoiceRepository.AddAsync(creditNote, cancellationToken);
                await unitOfWork.SaveChangesAsync(cancellationToken);
                return true;
            },
            committed => committed,
            ct);

        return new IssueInvoiceResult(true, null);
    }

    private static List<InvoiceLineInput> BuildLines(Domain.Order.Aggregates.Order order, decimal orderDiscount)
    {
        var grossTotal = order.OrderItems.Sum(i => i.TotalPrice.Amount);
        var lines = new List<InvoiceLineInput>(order.OrderItems.Count);
        var allocatedDiscount = 0m;

        var items = order.OrderItems.ToList();

        for (var index = 0; index < items.Count; index++)
        {
            var item = items[index];
            var gross = TaxCalculator.Round(item.TotalPrice.Amount);

            decimal lineDiscount;
            if (orderDiscount <= 0 || grossTotal <= 0)
            {
                lineDiscount = 0m;
            }
            else if (index == items.Count - 1)
            {
                lineDiscount = TaxCalculator.Round(orderDiscount - allocatedDiscount);
            }
            else
            {
                lineDiscount = TaxCalculator.Round(orderDiscount * gross / grossTotal);
                allocatedDiscount += lineDiscount;
            }

            var taxable = TaxCalculator.Round(gross - lineDiscount);

            var lineTax = TaxCalculator.ExtractTax(taxable, item.TaxPercentage);

            lines.Add(new InvoiceLineInput(
                item.Id.Value,
                item.ProductName,
                item.Sku,
                item.Quantity,
                item.UnitPrice.Amount,
                gross,
                lineDiscount,
                taxable,
                item.TaxPercentage,
                lineTax,
                TaxCalculator.NetOf(taxable, lineTax),
                item.TaxCategoryName));
        }

        return lines;
    }

    private int ResolveFiscalYear(DateTime moment)
    {
        var start = new DateTime(moment.Year, _options.FiscalYearStartMonth, _options.FiscalYearStartDay, 0, 0, 0, DateTimeKind.Utc);
        return moment >= start ? moment.Year : moment.Year - 1;
    }
}
