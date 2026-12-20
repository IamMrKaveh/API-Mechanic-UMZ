using Domain.Inventory.Aggregates;
using Domain.Inventory.Enums;
using Domain.Inventory.Interfaces;
using Domain.Inventory.ValueObjects;
using Domain.Order.Interfaces;
using Domain.User.ValueObjects;
using Domain.Variant.ValueObjects;
using Infrastructure.Inventory.Services;
using SharedKernel.Results;
using Tests.TestInfrastructure.Assertions;
using SharedKernel.Abstractions.Interfaces;
using NSubstitute;

namespace Tests.Infrastructure.Inventory.Services;

public class InventoryServiceTests : HandlerTestBase
{
    private readonly IInventoryRepository _inventoryRepository = Substitute.For<IInventoryRepository>();
    private readonly IOrderRepository _orderRepository = Substitute.For<IOrderRepository>();
    private readonly InventoryService _sut;

    public InventoryServiceTests()
    {
        _sut = new InventoryService(_inventoryRepository, _orderRepository, UnitOfWork, AuditService, DateTimeProvider);
    }

    private static global::Domain.Inventory.Aggregates.Inventory NewInventory(int stock = 10) =>
        new InventoryBuilder().WithInitialStock(stock).Build();

    [Fact]
    public async Task ReserveStockAsync_WhenInventoryIsMissing_ReturnsNotFound()
    {
        _inventoryRepository.GetByVariantIdAsync(Arg.Any<VariantId>(), Arg.Any<CancellationToken>())
            .Returns((global::Domain.Inventory.Aggregates.Inventory?)null);

        var result = await _sut.ReserveStockAsync(
            VariantId.NewId(), StockQuantity.Create(2), "REF-1", ct: CancellationToken.None);

        result.ShouldFailWith(ErrorCode.NotFound);
        await UnitOfWork.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    [Fact]
    public async Task ReserveStockAsync_WhenStockIsSufficient_ReservesAndSaves()
    {
        var inventory = NewInventory(stock: 10);
        _inventoryRepository.GetByVariantIdAsync(Arg.Any<VariantId>(), Arg.Any<CancellationToken>())
            .Returns(inventory);

        var result = await _sut.ReserveStockAsync(
            inventory.VariantId, StockQuantity.Create(3), "ORDER-1", ct: CancellationToken.None);

        result.ShouldBeSuccess();
        inventory.AvailableQuantity.ShouldBe(7);
        _inventoryRepository.Received(1).Update(inventory);
        await UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ReserveStockAsync_WhenStockIsInsufficient_ReturnsFailureWithoutSaving()
    {
        var inventory = NewInventory(stock: 2);
        _inventoryRepository.GetByVariantIdAsync(Arg.Any<VariantId>(), Arg.Any<CancellationToken>())
            .Returns(inventory);

        var result = await _sut.ReserveStockAsync(
            inventory.VariantId, StockQuantity.Create(5), "ORDER-1", ct: CancellationToken.None);

        result.ShouldFailWith("StockQuantity.Insufficient");
        _inventoryRepository.DidNotReceiveWithAnyArgs().Update(default!);
        await UnitOfWork.DidNotReceiveWithAnyArgs().SaveChangesAsync(default);
    }

    [Fact]
    public async Task ReserveStockAsync_WhenConcurrencyConflict_ReturnsFailure()
    {
        var inventory = NewInventory(stock: 10);
        _inventoryRepository.GetByVariantIdAsync(Arg.Any<VariantId>(), Arg.Any<CancellationToken>())
            .Returns(inventory);
        UnitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>())
            .Throws(new ConcurrencyException("conflict"));

        var result = await _sut.ReserveStockAsync(
            inventory.VariantId, StockQuantity.Create(2), "ORDER-1", ct: CancellationToken.None);

        result.ShouldFailWith(ErrorCode.Failure);
    }

    [Fact]
    public async Task ReleaseReservationAsync_WhenReserved_ReleasesAndSaves()
    {
        var inventory = NewInventory(stock: 10);
        inventory.ReserveStock(StockQuantity.Create(4), "ORDER-7", TestClock.UtcNow);
        _inventoryRepository.GetByVariantIdWithLedgerAsync(Arg.Any<VariantId>(), Arg.Any<CancellationToken>())
            .Returns(inventory);

        var result = await _sut.ReleaseReservationAsync(
            inventory.VariantId, StockQuantity.Create(4), "ORDER-7", ct: CancellationToken.None);

        result.ShouldBeSuccess();
        inventory.AvailableQuantity.ShouldBe(10);
        _inventoryRepository.Received(1).Update(inventory);
        await UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ReleaseReservationAsync_WhenInventoryIsMissing_ReturnsNotFound()
    {
        _inventoryRepository.GetByVariantIdWithLedgerAsync(Arg.Any<VariantId>(), Arg.Any<CancellationToken>())
            .Returns((global::Domain.Inventory.Aggregates.Inventory?)null);

        var result = await _sut.ReleaseReservationAsync(
            VariantId.NewId(), StockQuantity.Create(1), "ORDER-1", ct: CancellationToken.None);

        result.ShouldFailWith(ErrorCode.NotFound);
    }

    [Fact]
    public async Task AdjustStockAsync_WhenInventoryExists_AdjustsAndSaves()
    {
        var inventory = NewInventory(stock: 10);
        _inventoryRepository.GetByVariantIdAsync(Arg.Any<VariantId>(), Arg.Any<CancellationToken>())
            .Returns(inventory);

        var result = await _sut.AdjustStockAsync(
            inventory.VariantId, StockQuantity.Create(5), UserId.NewId(), "recount", CancellationToken.None);

        result.ShouldBeSuccess();
        _inventoryRepository.Received(1).Update(inventory);
        await UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AdjustStockAsync_WhenInventoryIsMissing_ReturnsNotFound()
    {
        _inventoryRepository.GetByVariantIdAsync(Arg.Any<VariantId>(), Arg.Any<CancellationToken>())
            .Returns((global::Domain.Inventory.Aggregates.Inventory?)null);

        var result = await _sut.AdjustStockAsync(
            VariantId.NewId(), StockQuantity.Create(5), UserId.NewId(), "recount", CancellationToken.None);

        result.ShouldFailWith(ErrorCode.NotFound);
    }

    [Fact]
    public async Task ReturnStockForOrderAsync_WhenOrderDoesNotExist_ReturnsNotFound()
    {
        _orderRepository.FindByIdAsync(Arg.Any<global::Domain.Order.ValueObjects.OrderId>(), Arg.Any<CancellationToken>())
            .Returns((global::Domain.Order.Aggregates.Order?)null);

        var result = await _sut.ReturnStockForOrderAsync(
            global::Domain.Order.ValueObjects.OrderId.NewId(), Guid.NewGuid(), "return", CancellationToken.None);

        result.ShouldFailWith(ErrorCode.NotFound);
    }

    [Fact]
    public async Task ReturnStockForOrderAsync_WhenOrderExists_ReturnsStockAndSaves()
    {
        var userId = UserId.NewId();
        var variantId = VariantId.NewId();
        var productId = global::Domain.Product.ValueObjects.ProductId.NewId();
        var order = new OrderBuilder()
            .WithUserId(userId)
            .WithItemSnapshots(new OrderItemSnapshotBuilder()
                .WithVariantId(variantId)
                .WithProductId(productId)
                .WithQuantity(2)
                .WithUnitPrice(100_000m, "IRT")
                .Build())
            .Build();
        order.ClearDomainEvents();
        var inventory = new InventoryBuilder().WithVariantId(variantId).WithInitialStock(8).Build();
        _orderRepository.FindByIdAsync(Arg.Any<global::Domain.Order.ValueObjects.OrderId>(), Arg.Any<CancellationToken>())
            .Returns(order);
        _inventoryRepository.GetByVariantIdAsync(Arg.Any<VariantId>(), Arg.Any<CancellationToken>())
            .Returns(inventory);

        var result = await _sut.ReturnStockForOrderAsync(
            order.Id, Guid.NewGuid(), "customer return", CancellationToken.None);

        result.ShouldBeSuccess();
        _inventoryRepository.Received(1).Update(inventory);
        await UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ReturnStockForOrderAsync_WhenSaveFails_LogsErrorAndReturnsFailure()
    {
        var userId = UserId.NewId();
        var order = new OrderBuilder().WithUserId(userId).Build();
        order.ClearDomainEvents();
        _orderRepository.FindByIdAsync(Arg.Any<global::Domain.Order.ValueObjects.OrderId>(), Arg.Any<CancellationToken>())
            .Returns(order);
        _inventoryRepository.GetByVariantIdAsync(Arg.Any<VariantId>(), Arg.Any<CancellationToken>())
            .Returns((global::Domain.Inventory.Aggregates.Inventory?)null);
        UnitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>())
            .Throws(new InvalidOperationException("db down"));

        var result = await _sut.ReturnStockForOrderAsync(
            order.Id, Guid.NewGuid(), "return", CancellationToken.None);

        result.ShouldFailWith(ErrorCode.Failure);
        await AuditService.Received(1).LogErrorAsync(
            Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RollbackReservationsAsync_WhenReservationsExist_ReleasesThem()
    {
        var inventory = NewInventory(stock: 10);
        inventory.ReserveStock(StockQuantity.Create(4), "ORDER-9", TestClock.UtcNow);
        _inventoryRepository.GetByReferenceNumberAsync("ORDER-9", Arg.Any<CancellationToken>())
            .Returns([inventory]);

        var result = await _sut.RollbackReservationsAsync("ORDER-9", CancellationToken.None);

        result.ShouldBeSuccess();
        inventory.AvailableQuantity.ShouldBe(10);
        _inventoryRepository.Received(1).Update(inventory);
        await UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RollbackReservationsAsync_PassesReferenceNumberToRepository()
    {
        var matching = NewInventory(stock: 10);
        matching.ReserveStock(StockQuantity.Create(4), "ORDER-9", TestClock.UtcNow);
        var other = NewInventory(stock: 10);
        other.ReserveStock(StockQuantity.Create(3), "ORDER-OTHER", TestClock.UtcNow);
        _inventoryRepository.GetByReferenceNumberAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(call => call.Arg<string>() == "ORDER-9"
                ? [matching]
                : [other]);

        var result = await _sut.RollbackReservationsAsync("ORDER-9", CancellationToken.None);

        result.ShouldBeSuccess();
        await _inventoryRepository.Received(1).GetByReferenceNumberAsync("ORDER-9", Arg.Any<CancellationToken>());
        matching.AvailableQuantity.ShouldBe(10);
        other.AvailableQuantity.ShouldBe(7);
        _inventoryRepository.Received(1).Update(matching);
        _inventoryRepository.DidNotReceive().Update(other);
    }

    [Fact]
    public async Task RollbackReservationsAsync_WhenLedgerAndReservedMismatch_MarksReviewWithoutReleasingStock()
    {
        var inventory = NewInventory(stock: 10);
        inventory.ReserveStock(StockQuantity.Create(4), "ORDER-MISMATCH", TestClock.UtcNow);
        inventory.ReservedQuantity.GetType().GetProperty("Value")!.SetValue(inventory.ReservedQuantity, 1);
        _inventoryRepository.GetByReferenceNumberAsync("ORDER-MISMATCH", Arg.Any<CancellationToken>())
            .Returns([inventory]);

        var result = await _sut.RollbackReservationsAsync("ORDER-MISMATCH", CancellationToken.None);

        result.ShouldFailWith("Inventory.ReservationMismatch");
        inventory.ReservedQuantity.Value.ShouldBe(1);
        inventory.LedgerEntries.Count(entry => entry.EventType == StockEventType.ReservationReviewRequired).ShouldBe(1);
        _inventoryRepository.Received(1).Update(inventory);
        await AuditService.Received(1).LogWarningAsync(
            Arg.Is<string>(message => message!.Contains("ORDER-MISMATCH")), Arg.Any<CancellationToken>());
        await UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RollbackReservationsAsync_WhenFirstVariantMismatches_StillReleasesTheSecondVariant()
    {
        var mismatched = NewInventory(stock: 10);
        mismatched.ReserveStock(StockQuantity.Create(4), "ORDER-MIXED", TestClock.UtcNow);
        mismatched.ReservedQuantity.GetType().GetProperty("Value")!.SetValue(mismatched.ReservedQuantity, 1);

        var healthy = NewInventory(stock: 10);
        healthy.ReserveStock(StockQuantity.Create(3), "ORDER-MIXED", TestClock.UtcNow);

        _inventoryRepository.GetByReferenceNumberAsync("ORDER-MIXED", Arg.Any<CancellationToken>())
            .Returns([mismatched, healthy]);

        var result = await _sut.RollbackReservationsAsync("ORDER-MIXED", CancellationToken.None);

        result.ShouldFailWith("Inventory.ReservationMismatch");
        mismatched.ReservedQuantity.Value.ShouldBe(1);
        mismatched.LedgerEntries.Count(entry => entry.EventType == StockEventType.ReservationReviewRequired).ShouldBe(1);
        healthy.ReservedQuantity.Value.ShouldBe(0);
        healthy.AvailableQuantity.ShouldBe(10);
        healthy.LedgerEntries.Count(entry => entry.EventType == StockEventType.ReservationRelease).ShouldBe(1);
        _inventoryRepository.Received(1).Update(mismatched);
        _inventoryRepository.Received(1).Update(healthy);
        await UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RollbackReservationsAsync_WhenNoReservations_DoesNothingButSaves()
    {
        _inventoryRepository.GetByReferenceNumberAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns([]);

        var result = await _sut.RollbackReservationsAsync("UNKNOWN-REF", CancellationToken.None);

        result.ShouldBeSuccess();
        _inventoryRepository.DidNotReceiveWithAnyArgs().Update(default!);
        await UnitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RollbackReservationsAsync_WhenSaveFails_ReturnsFailureAndLogsError()
    {
        _inventoryRepository.GetByReferenceNumberAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns([]);
        UnitOfWork.SaveChangesAsync(Arg.Any<CancellationToken>())
            .Throws(new InvalidOperationException("db down"));

        var result = await _sut.RollbackReservationsAsync("REF", CancellationToken.None);

        result.ShouldFailWith(ErrorCode.Failure);
        await AuditService.Received(1).LogErrorAsync(
            Arg.Is<string>(message => message!.Contains("REF") && message.Contains("db down")),
            Arg.Any<CancellationToken>());
    }
}


