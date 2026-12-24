using Application.Loyalty.Features.Shared;

namespace Application.Loyalty.Contracts;

public interface ILoyaltyQueryService
{
    Task<LoyaltyAccountDto> GetAccountAsync(Guid userId, CancellationToken ct = default);

    Task<IReadOnlyList<LoyaltyTierDto>> GetTiersAsync(CancellationToken ct = default);

    Task<IReadOnlyList<LoyaltyEntryDto>> GetHistoryAsync(
        Guid userId,
        int page,
        int pageSize,
        CancellationToken ct = default);
}
