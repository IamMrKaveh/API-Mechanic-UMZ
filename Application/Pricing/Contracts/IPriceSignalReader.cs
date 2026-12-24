using Application.Pricing.Features.Shared;

namespace Application.Pricing.Contracts;

public interface IPriceSignalReader
{
    Task<IReadOnlyList<PriceSignalDto>> ReadSignalsAsync(int limit, CancellationToken ct = default);
}
