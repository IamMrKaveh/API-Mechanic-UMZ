using Application.Common.Validation;

namespace Application.Inventory.Features.Commands.ReconcileStock;

public class ReconcileStockValidator : AbstractValidator<ReconcileStockCommand>
{
    public ReconcileStockValidator()
    {
        this.RuleForRequiredId(x => x.VariantId);
    }
}