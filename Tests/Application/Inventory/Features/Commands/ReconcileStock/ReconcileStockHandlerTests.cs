using Application.Audit.Contracts;
using Application.Common.Interfaces;
using Application.Inventory.Features.Commands.ReconcileStock;
using Domain.Inventory.Interfaces;
using Domain.Inventory.ValueObjects;
using Domain.User.ValueObjects;
using Domain.Variant.ValueObjects;
using SharedKernel.Results;
using Tests.TestInfrastructure.Assertions;
using Tests.TestInfrastructure.Builders;
using Inv = Domain.Inventory.Aggregates.Inventory;
using SharedKernel.Abstractions.Interfaces;
using NSubstitute;

namespace Tests.Application.Inventory.Features.Commands.ReconcileStock;

public class ReconcileStockHandlerTests : HandlerTestBase
{
    private readonly IInventoryRepository _inventoryRepository = Substitute.For<IInventoryRepository>(); private readonly ReconcileStockHandler _sut;

    public ReconcileStockHandlerTests()
    {
        CurrentUserService.UserId.Returns((Guid?)Guid.NewGuid());
        _sut = new ReconcileStockHandler(_inventoryRepository, AuditService, CurrentUserService, DateTimeProvider);
    }

    [Fact]
    public async Task Handle_WhenInventoryNotFound_ReturnsNotFound()
    {
        _inventoryRepository
            .GetByVariantIdWithLedgerAsync(Arg.Any<VariantId>(), Arg.Any<CancellationToken>())
            .Returns((Inv?)null);

        var result = await _sut.Handle(
            new ReconcileStockCommand(Guid.NewGuid()),
            CancellationToken.None);

        result.ShouldFailWith(ErrorCode.NotFound);
    }

    [Fact]
    public async Task Handle_ReconcilesStockToLedgerSumAndAudits()
    {
        // Opening StockIn ledger entry of +10 (builder initial stock).
        var inventory = new InventoryBuilder().WithInitialStock(10).Build();

        // Simulate out-of-band drift: quantity changed without a ledger entry.
        typeof(Inv).GetProperty(nameof(Inv.StockQuantity))!
            .SetValue(inventory, StockQuantity.Create(3));

        _inventoryRepository
            .GetByVariantIdWithLedgerAsync(Arg.Any<VariantId>(), Arg.Any<CancellationToken>())
            .Returns(inventory);

        var result = await _sut.Handle(
            new ReconcileStockCommand(inventory.VariantId.Value),
            CancellationToken.None);

        result.ShouldBeSuccess();
        inventory.StockQuantity.Value.ShouldBe(10);
        _inventoryRepository.Received(1).Update(inventory);
        await AuditService.Received(1).LogInventoryEventAsync(
            inventory.VariantId,
            "ReconcileStock",
            Arg.Any<string>(),
            Arg.Any<UserId?>());
    }
}
