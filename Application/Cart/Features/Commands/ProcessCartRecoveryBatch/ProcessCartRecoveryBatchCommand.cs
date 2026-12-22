using Application.Cart.Features.Shared;

namespace Application.Cart.Features.Commands.ProcessCartRecoveryBatch;

public sealed record ProcessCartRecoveryBatchCommand(int? BatchSize = null)
    : ICommand<CartRecoveryBatchResultDto>, IBypassTransactionBehavior;
