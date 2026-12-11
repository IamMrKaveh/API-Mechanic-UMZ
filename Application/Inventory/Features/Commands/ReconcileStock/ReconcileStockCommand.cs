namespace Application.Inventory.Features.Commands.ReconcileStock;

/// <summary>
/// Reconciles the variant's stock quantity against its stock ledger:
/// the handler recomputes the expected quantity as the sum of ledger
/// deltas and adjusts the inventory by the difference.
/// </summary>
public record ReconcileStockCommand(
    Guid VariantId) : ICommand;