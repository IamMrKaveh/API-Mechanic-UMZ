using Domain.Cart.Aggregates;
using Domain.Cart.ValueObjects;
using Domain.User.ValueObjects;
using SharedKernel.Models;

namespace Domain.Cart.Interfaces;

public sealed record EligibleCartCandidate(
    CartId CartId,
    UserId UserId,
    DateTime LastActivityAt);

public interface ICartRecoveryJourneyRepository
{
    Task<CartRecoveryJourney?> GetByIdAsync(CartRecoveryJourneyId id, CancellationToken ct = default);

    Task<CartRecoveryJourney?> GetActiveByCartIdAsync(CartId cartId, CancellationToken ct = default);

    Task<bool> HasJourneySinceAsync(UserId userId, DateTime since, CancellationToken ct = default);

    Task AddAsync(CartRecoveryJourney journey, CancellationToken ct = default);

    void Update(CartRecoveryJourney journey);

    Task<PaginatedResult<EligibleCartCandidate>> GetEligibleCartsAsync(
        DateTime activityCutoff,
        DateTime journeyCutoff,
        int page,
        int pageSize,
        CancellationToken ct = default);
}
