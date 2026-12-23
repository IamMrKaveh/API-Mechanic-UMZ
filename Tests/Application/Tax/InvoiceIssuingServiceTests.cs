using Application.Tax.Contracts;
using Application.Tax.Options;
using Application.Tax.Services;
using Domain.Order.Interfaces;
using OrderAggregate = Domain.Order.Aggregates.Order;
using Domain.Order.ValueObjects;
using Domain.Payment.ValueObjects;
using Domain.Tax.Aggregates;
using Domain.Tax.Interfaces;
using Domain.Tax.Services;
using Domain.Tax.ValueObjects;
using Microsoft.Extensions.Options;

namespace Tests.Application.Tax;

public class InvoiceIssuingServiceTests : HandlerTestBase
{
    private static readonly DateTime Now = new(2026, 12, 23, 9, 0, 0, DateTimeKind.Utc);

    private readonly IOrderRepository _orders = Substitute.For<IOrderRepository>();
    private readonly IInvoiceRepository _invoices = Substitute.For<IInvoiceRepository>();
    private readonly ITaxRepository _taxes = Substitute.For<ITaxRepository>();
    private readonly ITaxResolutionService _resolution = Substitute.For<ITaxResolutionService>();

    public InvoiceIssuingServiceTests()
    {
        SetUtcNow(Now);
        SetupUnitOfWorkTransactionPassthrough<bool>();
        _resolution.ResolveShippingTaxAsync(Arg.Any<decimal>(), Arg.Any<DateTime>(), Arg.Any<CancellationToken>())
            .Returns(0m);
        _invoices.AllocateNextNumberAsync(Arg.Any<string>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(1L);
        _taxes.GetSellerIdentityAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Seller());
    }

    private InvoiceIssuingService CreateService() => new(
        _orders,
        _invoices,
        _taxes,
        _resolution,
        UnitOfWork,
        DateTimeProvider,
        Options.Create(new TaxOptions()));

    private static SellerIdentity Seller() => SellerIdentity.Create(
        "platform",
        "شرکت تست",
        "10103948211",
        "411598741263",
        "تهران",
        "1234567890",
        "02188776655",
        null,
        Now);

    private static OrderAggregate PaidOrder(decimal taxPercentage = 10m)
    {
        var order = new OrderBuilder()
            .WithShippingCost(0m)
            .WithDiscountAmount(0m)
            .WithItemSnapshots(new OrderItemSnapshotBuilder()
                .WithUnitPrice(550_000m)
                .WithQuantity(2)
                .WithTax("عمومی", taxPercentage, 100_000m)
                .Build())
            .Build();

        order.MarkAsPaid(PaymentTransactionId.NewId());
        order.ClearDomainEvents();
        return order;
    }

    [Fact]
    public async Task IssueForOrder_StoresTheRateThatWasEffectiveAtCheckout()
    {
        var order = PaidOrder(taxPercentage: 9m);
        _orders.FindByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        _invoices.GetByOrderIdAsync(order.Id.Value, Arg.Any<CancellationToken>()).Returns((Invoice?)null);

        Invoice? captured = null;
        await _invoices.AddAsync(Arg.Do<Invoice>(i => captured = i), Arg.Any<CancellationToken>());

        var result = await CreateService().IssueForOrderAsync(order.Id.Value, CancellationToken.None);

        result.Issued.ShouldBeTrue();
        captured.ShouldNotBeNull();
        captured!.Lines.Single().TaxPercentage.ShouldBe(9m);
        captured.TaxAmount.ShouldBe(captured.Lines.Sum(l => l.TaxAmount));
    }

    [Fact]
    public async Task IssueForOrder_SecondPaidEventDoesNotIssueASecondInvoice()
    {
        var order = PaidOrder();
        _orders.FindByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        _invoices.GetByOrderIdAsync(order.Id.Value, Arg.Any<CancellationToken>())
            .Returns(Invoice.Issue(
                InvoiceId.NewId(),
                "platform",
                2026,
                1,
                order.Id.Value,
                new InvoiceSellerSnapshot("فروشنده", "1", null, "نشانی", "1", "1"),
                new InvoiceBuyerSnapshot(order.UserId.Value, "خریدار", "09123456789", "نشانی", "1"),
                [new InvoiceLineInput(null, "کالا", "SKU", 1, 100m, 100m, 0m, 100m, 0m, 0m, 100m, null)],
                0m,
                0m,
                "IRT",
                Now));

        var result = await CreateService().IssueForOrderAsync(order.Id.Value, CancellationToken.None);

        result.Issued.ShouldBeTrue();
        await _invoices.DidNotReceive().AddAsync(Arg.Any<Invoice>(), Arg.Any<CancellationToken>());
        await _invoices.DidNotReceive().AllocateNextNumberAsync(
            Arg.Any<string>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task IssueForOrder_RefusesAnUnpaidOrder()
    {
        var order = new OrderBuilder().Build();
        _orders.FindByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);

        var result = await CreateService().IssueForOrderAsync(order.Id.Value, CancellationToken.None);

        result.Issued.ShouldBeFalse();
        await _invoices.DidNotReceive().AddAsync(Arg.Any<Invoice>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task IssueForOrder_RefusesWhenNoSellerIdentityExists()
    {
        var order = PaidOrder();
        _orders.FindByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        _invoices.GetByOrderIdAsync(order.Id.Value, Arg.Any<CancellationToken>()).Returns((Invoice?)null);
        _taxes.GetSellerIdentityAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((SellerIdentity?)null);

        var result = await CreateService().IssueForOrderAsync(order.Id.Value, CancellationToken.None);

        result.Issued.ShouldBeFalse();
        result.Reason.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task IssueForOrder_AllocatesTheDiscountProportionallyAndKeepsTheTotal()
    {
        var order = new OrderBuilder()
            .WithShippingCost(0m)
            .WithDiscountAmount(100_000m)
            .WithItemSnapshots(
                new OrderItemSnapshotBuilder().WithUnitPrice(500_000m).WithQuantity(1).WithTax("عمومی", 9m, 0m).Build(),
                new OrderItemSnapshotBuilder().WithUnitPrice(500_000m).WithQuantity(1).WithTax("عمومی", 9m, 0m).Build())
            .Build();

        order.MarkAsPaid(PaymentTransactionId.NewId());
        order.ClearDomainEvents();

        _orders.FindByIdAsync(order.Id, Arg.Any<CancellationToken>()).Returns(order);
        _invoices.GetByOrderIdAsync(order.Id.Value, Arg.Any<CancellationToken>()).Returns((Invoice?)null);

        Invoice? captured = null;
        await _invoices.AddAsync(Arg.Do<Invoice>(i => captured = i), Arg.Any<CancellationToken>());

        await CreateService().IssueForOrderAsync(order.Id.Value, CancellationToken.None);

        captured.ShouldNotBeNull();
        captured!.DiscountAmount.ShouldBe(100_000m);
        captured.Lines.Sum(l => l.DiscountAmount).ShouldBe(100_000m);
        captured.TotalAmount.ShouldBe(captured.SubTotal - captured.DiscountAmount + captured.ShippingCost);
        captured.TaxAmount.ShouldBe(captured.Lines.Sum(l => l.TaxAmount));
    }

    [Fact]
    public async Task IssueCreditNote_SecondReturnDoesNotCreateASecondCreditNote()
    {
        var order = PaidOrder();
        var original = Invoice.Issue(
            InvoiceId.NewId(),
            "platform",
            2026,
            1,
            order.Id.Value,
            new InvoiceSellerSnapshot("فروشنده", "1", null, "نشانی", "1", "1"),
            new InvoiceBuyerSnapshot(order.UserId.Value, "خریدار", "09123456789", "نشانی", "1"),
            [new InvoiceLineInput(null, "کالا", "SKU", 1, 100m, 100m, 0m, 100m, 0m, 0m, 100m, null)],
            0m,
            0m,
            "IRT",
            Now);

        _invoices.GetByOrderIdAsync(order.Id.Value, Arg.Any<CancellationToken>()).Returns(original);
        _invoices.ListCreditNotesAsync(original.Id, Arg.Any<CancellationToken>())
            .Returns([Invoice.IssueCreditNote(
                InvoiceId.NewId(),
                original,
                "بازگشت",
                2,
                [new InvoiceLineInput(null, "کالا", "SKU", 1, 100m, 100m, 0m, 100m, 0m, 0m, 100m, null)],
                0m,
                0m,
                Now)]);

        var result = await CreateService().IssueCreditNoteAsync(order.Id.Value, "بازگشت", CancellationToken.None);

        result.Issued.ShouldBeTrue();
        await _invoices.DidNotReceive().AddAsync(Arg.Any<Invoice>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task IssueCreditNote_RefusesWhenTheOrderHasNoInvoice()
    {
        _invoices.GetByOrderIdAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns((Invoice?)null);

        var result = await CreateService().IssueCreditNoteAsync(Guid.NewGuid(), "بازگشت", CancellationToken.None);

        result.Issued.ShouldBeFalse();
    }
}
