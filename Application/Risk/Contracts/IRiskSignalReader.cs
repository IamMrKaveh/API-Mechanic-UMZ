using Application.Risk.Features.Shared;

namespace Application.Risk.Contracts;

public interface IRiskSignalReader
{
    Task<OrderRiskSignalsDto?> ReadAsync(Guid orderId, CancellationToken ct = default);
}
