using Application.Common.Events;
using Application.Tax.Contracts;
using Application.Tax.Features.Shared;
using Application.Tax.EventHandlers;
using Application.Tax.Features.Commands.IssueInvoice;
using Application.Tax.Features.Queries.GetInvoiceById;
using Application.Tax.Features.Queries.GetOrderInvoices;
using Application.Tax.Services;
using Domain.Order.Events;
using Domain.Order.ValueObjects;
using Domain.Tax.Aggregates;
using Domain.Tax.Interfaces;
using Domain.Tax.ValueObjects;
using Domain.Payment.ValueObjects;
using Domain.User.ValueObjects;
using SharedContracts.FeatureManagement;

namespace Tests.Application.Tax;

public class TaxFeatureTests : HandlerTestBase
{
    private static readonly DateTime Now = new(2026, 12, 23, 9, 0, 0, DateTimeKind.Utc);

    private readonly IInvoiceRepository _invoices = Substitute.For<IInvoiceRepository>();
    private readonly ITaxQueryService _taxQuery = Substitute.For<ITaxQueryService>();
    private readonly IInvoiceIssuingService _issuing = Substitute.For<IInvoiceIssuingService>();
    private readonly IFeatureManager _features = Substitute.For<IFeatureManager>();

    public TaxFeatureTests()
    {
        SetUtcNow(Now);
        _features.IsEnabledAsync(FeatureFlags.TaxInvoice).Returns(true);
    }

    private static Invoice SampleInvoice(Guid buyerUserId) => Invoice.Issue(
        InvoiceId.NewId(),
        "platform",
        2026,
        1,
        Guid.NewGuid(),
        new InvoiceSellerSnapshot("فروشنده", "10103948211", null, "نشانی", "1", "1"),
        new InvoiceBuyerSnapshot(buyerUserId, "خریدار", "09123456789", "نشانی", "1"),
        [new InvoiceLineInput(null, "کالا", "SKU", 1, 100m, 100m, 0m, 100m, 0m, 0m, 100m, null)],
        0m,
        0m,
        "IRT",
        Now);

    [Fact]
    public async Task GetInvoiceById_AnotherUserCannotReadTheInvoice()
    {
        var owner = Guid.NewGuid();
        var invoice = SampleInvoice(owner);
        _invoices.GetByIdWithLinesAsync(invoice.Id, Arg.Any<CancellationToken>()).Returns(invoice);
        AuthenticateAs();

        var result = await new GetInvoiceByIdHandler(_invoices, CurrentUserService, _features)
            .Handle(new GetInvoiceByIdQuery(invoice.Id.Value), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Type.ShouldBe(ErrorType.Forbidden);
    }

    [Fact]
    public async Task GetInvoiceById_TheOwnerReadsTheInvoice()
    {
        var owner = AuthenticateAs();
        var invoice = SampleInvoice(owner);
        _invoices.GetByIdWithLinesAsync(invoice.Id, Arg.Any<CancellationToken>()).Returns(invoice);

        var result = await new GetInvoiceByIdHandler(_invoices, CurrentUserService, _features)
            .Handle(new GetInvoiceByIdQuery(invoice.Id.Value), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.BuyerFullName.ShouldBe("خریدار");
    }

    [Fact]
    public async Task GetInvoiceById_AnAdminReadsAnyInvoice()
    {
        AuthenticateAs(isAdmin: true);
        var invoice = SampleInvoice(Guid.NewGuid());
        _invoices.GetByIdWithLinesAsync(invoice.Id, Arg.Any<CancellationToken>()).Returns(invoice);

        var result = await new GetInvoiceByIdHandler(_invoices, CurrentUserService, _features)
            .Handle(new GetInvoiceByIdQuery(invoice.Id.Value), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
    }

    [Fact]
    public async Task GetInvoiceById_FlagOffFailsWithoutTouchingTheRepository()
    {
        _features.IsEnabledAsync(FeatureFlags.TaxInvoice).Returns(false);
        AuthenticateAs();

        var result = await new GetInvoiceByIdHandler(_invoices, CurrentUserService, _features)
            .Handle(new GetInvoiceByIdQuery(Guid.NewGuid()), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        await _invoices.DidNotReceive().GetByIdWithLinesAsync(Arg.Any<InvoiceId>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task GetOrderInvoices_AnotherUserCannotListTheInvoicesOfAnOrder()
    {
        var orderId = Guid.NewGuid();
        AuthenticateAs();
        _taxQuery.GetOrderInvoicesAsync(orderId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<InvoiceDto>>([new InvoiceDto { Id = Guid.NewGuid() }]));
        _taxQuery.IsOrderOwnedByAsync(orderId, Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(false);

        var result = await new GetOrderInvoicesHandler(_taxQuery, CurrentUserService, _features)
            .Handle(new GetOrderInvoicesQuery(orderId), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Type.ShouldBe(ErrorType.Forbidden);
    }

    [Fact]
    public async Task GetOrderInvoices_AnEmptyOrderIsNotAForbiddenLookup()
    {
        AuthenticateAs();
        _taxQuery.GetOrderInvoicesAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<InvoiceDto>>([]));

        var result = await new GetOrderInvoicesHandler(_taxQuery, CurrentUserService, _features)
            .Handle(new GetOrderInvoicesQuery(Guid.NewGuid()), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBeEmpty();
    }

    [Fact]
    public async Task IssueInvoice_FlagOffNeverIssues()
    {
        _features.IsEnabledAsync(FeatureFlags.TaxInvoice).Returns(false);

        var result = await new IssueInvoiceHandler(_issuing, _invoices, _features)
            .Handle(new IssueInvoiceCommand(Guid.NewGuid()), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        await _issuing.DidNotReceive().IssueForOrderAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task OrderPaidHandler_FlagOffDoesNotIssue()
    {
        _features.IsEnabledAsync(FeatureFlags.TaxInvoice).Returns(false);
        var orderId = OrderId.NewId();

        await new OrderPaidInvoiceHandler(_issuing, _features).Handle(
            new DomainEventNotification<OrderPaidEvent>(
                new OrderPaidEvent(
                    orderId,
                    OrderNumber.Generate(new DateOnly(2026, 12, 23)),
                    UserId.NewId(),
                    PaymentTransactionId.NewId(),
                    100m,
                    "IRT")),
            CancellationToken.None);

        await _issuing.DidNotReceive().IssueForOrderAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task OrderPaidHandler_FlagOnIssuesExactlyOnce()
    {
        var orderId = OrderId.NewId();

        await new OrderPaidInvoiceHandler(_issuing, _features).Handle(
            new DomainEventNotification<OrderPaidEvent>(
                new OrderPaidEvent(
                    orderId,
                    OrderNumber.Generate(new DateOnly(2026, 12, 23)),
                    UserId.NewId(),
                    PaymentTransactionId.NewId(),
                    100m,
                    "IRT")),
            CancellationToken.None);

        await _issuing.Received(1).IssueForOrderAsync(orderId.Value, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task OrderCancelledHandler_AnUnpaidCancellationIssuesNoCreditNote()
    {
        await new OrderCancelledCreditNoteHandler(_issuing, _features).Handle(
            new DomainEventNotification<OrderCancelledEvent>(
                new OrderCancelledEvent(
                    OrderId.NewId(),
                    OrderNumber.Generate(new DateOnly(2026, 12, 23)),
                    UserId.NewId(),
                    "لغو",
                    WasPaid: false)),
            CancellationToken.None);

        await _issuing.DidNotReceive().IssueCreditNoteAsync(
            Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData("Shipped", false)]
    [InlineData("Delivered", false)]
    [InlineData("Returned", true)]
    public async Task OrderStatusHandler_OnlyAReturnIssuesACreditNote(string status, bool expected)
    {
        await new OrderReturnedCreditNoteHandler(_issuing, _features).Handle(
            new DomainEventNotification<OrderStatusChangedEvent>(
                new OrderStatusChangedEvent(
                    OrderId.NewId(),
                    OrderNumber.Generate(new DateOnly(2026, 12, 23)),
                    UserId.NewId(),
                    OrderStatusValue.Shipped,
                    OrderStatusValue.From(status))),
            CancellationToken.None);

        await _issuing.Received(expected ? 1 : 0).IssueCreditNoteAsync(
            Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }
}
