using Application.Inventory.Contracts;
using Application.Purchase.Contracts;
using Application.Purchase.Features.Commands.CreatePurchaseOrder;
using Domain.Inventory.ValueObjects;
using Domain.Order.ValueObjects;
using Domain.Purchase.Aggregates;
using Domain.Purchase.Enums;
using Domain.Purchase.Interfaces;
using Domain.Purchase.ValueObjects;
using Domain.User.ValueObjects;
using Domain.Variant.ValueObjects;
using Application.Purchase.Features.Commands.ReceivePurchaseOrder;
using Application.Purchase.Features.Commands.UpsertSupplier;
using Application.Purchase.Features.Queries.GetPurchaseSuggestions;
using FluentValidation.TestHelper;
using SharedKernel.Exceptions;
using SharedContracts.FeatureManagement;
using IPurchaseRepository = global::Domain.Purchase.Interfaces.IPurchaseRepository;
using IInventoryService = global::Application.Inventory.Contracts.IInventoryService;

namespace Tests.Phase3.Purchase;

public class PurchasePlanningTests : HandlerTestBase
{
    private static readonly DateTime Now = new(2026, 12, 23, 9, 0, 0, DateTimeKind.Utc);

    private readonly IPurchaseRepository _repository =
        Substitute.For<IPurchaseRepository>();
    private readonly IFeatureManager _features = Substitute.For<IFeatureManager>();
    private readonly IInventoryService _inventory =
        Substitute.For<IInventoryService>();

    public PurchasePlanningTests()
    {
        SetUtcNow(Now);
        _features.IsEnabledAsync(FeatureFlags.PurchasePlanning).Returns(true);
        SetupUnitOfWorkTransactionPassthrough<ServiceResult>();
    }

    [Fact]
    public void PurchaseOrder_ReceiveIsOnlyPossibleOnce()
    {
        var order = PurchaseOrder.Create(
            SupplierId.NewId(),
            null,
            [(VariantId.NewId(), 5)],
            null,
            Now);

        order.Receive(null, Now);
        order.Status.ShouldBe(PurchaseOrderStatus.Received);

        Should.Throw<DomainException>(() => order.Receive(null, Now));
    }

    [Fact]
    public void PurchaseOrder_CancelledOrderCannotBeEditedOrReceived()
    {
        var order = PurchaseOrder.Create(
            SupplierId.NewId(),
            null,
            [(VariantId.NewId(), 5)],
            null,
            Now);

        order.Cancel(Now);

        Should.Throw<DomainException>(() => order.Receive(null, Now));
        Should.Throw<DomainException>(() =>
            order.UpdateLines([(VariantId.NewId(), 2)], Now));
    }

    [Fact]
    public void PurchaseOrder_RejectsAnEmptyLineSet()
    {
        Should.Throw<DomainException>(() => PurchaseOrder.Create(SupplierId.NewId(), null, [], null, Now));
    }

    [Fact]
    public void PurchaseOrder_RejectsANonPositiveQuantity()
    {
        Should.Throw<DomainException>(() => PurchaseOrder.Create(
            SupplierId.NewId(),
            null,
            [(VariantId.NewId(), 0)],
            null,
            Now));
    }

    [Fact]
    public async Task CreateOrder_FlagOffFailsWithoutTouchingTheRepository()
    {
        _features.IsEnabledAsync(FeatureFlags.PurchasePlanning).Returns(false);

        var result = await new CreatePurchaseOrderHandler(_repository, UnitOfWork, _features, DateTimeProvider)
            .Handle(
                new CreatePurchaseOrderCommand(
                    Guid.NewGuid(),
                    null,
                    null,
                    [new PurchaseOrderLineInput(Guid.NewGuid(), 5)]),
                CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        await _repository.DidNotReceive().AddOrderAsync(Arg.Any<PurchaseOrder>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CreateOrder_InactiveSupplierIsRejected()
    {
        var supplier = Supplier.Create("تأمین‌کننده", null, null, null, 10, Now);
        supplier.Deactivate(Now);
        _repository.GetSupplierByIdAsync(Arg.Any<SupplierId>(), Arg.Any<CancellationToken>()).Returns(supplier);

        var result = await new CreatePurchaseOrderHandler(_repository, UnitOfWork, _features, DateTimeProvider)
            .Handle(
                new CreatePurchaseOrderCommand(
                    supplier.Id.Value,
                    null,
                    null,
                    [new PurchaseOrderLineInput(Guid.NewGuid(), 5)]),
                CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Message.ShouldContain("غیرفعال");
    }

    [Fact]
    public async Task CreateOrder_RejectsANegativeQuantityThroughTheValidator()
    {
        var validator = new CreatePurchaseOrderValidator();

        var result = validator.TestValidate(new CreatePurchaseOrderCommand(
            Guid.NewGuid(),
            null,
            null,
            [new PurchaseOrderLineInput(Guid.NewGuid(), -1)]));

        result.ShouldHaveValidationErrorFor("Lines[0].Quantity");
    }

    [Fact]
    public void UpsertSupplier_LeadTimeMustNotBeNegative()
    {
        new UpsertSupplierValidator()
            .TestValidate(new UpsertSupplierCommand(null, "تأمین‌کننده", null, null, null, -1))
            .ShouldHaveValidationErrorFor(x => x.LeadTimeDays);
    }

    [Fact]
    public void UpsertSupplier_AllowsAMissingLeadTime()
    {
        new UpsertSupplierValidator()
            .TestValidate(new UpsertSupplierCommand(null, "تأمین‌کننده", null, null, null, null))
            .ShouldNotHaveValidationErrorFor(x => x.LeadTimeDays);
    }

    [Fact]
    public void UpsertSupplier_RequiresAName()
    {
        new UpsertSupplierValidator()
            .TestValidate(new UpsertSupplierCommand(null, string.Empty, null, null, null, 5))
            .ShouldHaveValidationErrorFor(x => x.Name);
    }

    [Fact]
    public void ReceiveOrder_RequiresAnId()
    {
        new ReceivePurchaseOrderValidator()
            .TestValidate(new ReceivePurchaseOrderCommand(Guid.Empty, null))
            .ShouldHaveValidationErrorFor(x => x.Id);
    }

    [Fact]
    public async Task ReceiveOrder_RequiresAWarehouse()
    {
        var order = PurchaseOrder.Create(
            SupplierId.NewId(),
            null,
            [(VariantId.NewId(), 5)],
            null,
            Now);
        _repository.GetOrderByIdAsync(Arg.Any<PurchaseOrderId>(), Arg.Any<CancellationToken>()).Returns(order);

        var result = await new ReceivePurchaseOrderHandler(
                _repository,
                _inventory,
                UnitOfWork,
                CurrentUserService,
                _features,
                DateTimeProvider)
            .Handle(new ReceivePurchaseOrderCommand(order.Id.Value, null), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Message.ShouldContain("انبار");
    }

    [Fact]
    public async Task ReceiveOrder_AddsStockThroughTheInventoryPipeline()
    {
        var variantId = VariantId.NewId();
        var warehouseId = WarehouseId.NewId();
        var order = PurchaseOrder.Create(SupplierId.NewId(), null, [(variantId, 7)], null, Now);
        _repository.GetOrderByIdAsync(Arg.Any<PurchaseOrderId>(), Arg.Any<CancellationToken>()).Returns(order);
        _repository.GetSupplierByIdAsync(Arg.Any<SupplierId>(), Arg.Any<CancellationToken>())
            .Returns(Supplier.Create("تأمین‌کننده", null, null, null, 5, Now));
        AuthenticateAs(isAdmin: true);
        _inventory.ReceiveStockAsync(
                Arg.Any<VariantId>(),
                Arg.Any<StockQuantity>(),
                Arg.Any<UserId>(),
                Arg.Any<WarehouseId?>(),
                Arg.Any<string>(),
                Arg.Any<string?>(),
                Arg.Any<CancellationToken>())
            .Returns(ServiceResult.Success());

        var result = await new ReceivePurchaseOrderHandler(
                _repository,
                _inventory,
                UnitOfWork,
                CurrentUserService,
                _features,
                DateTimeProvider)
            .Handle(new ReceivePurchaseOrderCommand(order.Id.Value, warehouseId.Value), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value!.Status.ShouldBe(nameof(PurchaseOrderStatus.Received));
        await _inventory.Received(1).ReceiveStockAsync(
            variantId,
            Arg.Is<StockQuantity>(q => q != null && q.Value == 7),
            Arg.Any<UserId>(),
            warehouseId,
            Arg.Any<string>(),
            order.Id.Value.ToString(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Suggestions_FlagOffFails()
    {
        _features.IsEnabledAsync(FeatureFlags.PurchasePlanning).Returns(false);

        var result = await new GetPurchaseSuggestionsHandler(
                Substitute.For<IPurchaseQueryService>(),
                _features)
            .Handle(new GetPurchaseSuggestionsQuery(), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
    }
}
