using Domain.User.ValueObjects;
using Domain.Wallet.Interfaces;
using Domain.Wallet.ValueObjects;

namespace Infrastructure.Wallet.Repositories;

public sealed class WalletRepository(DBContext context)
    : Persistence.Repositories.RepositoryBase<Domain.Wallet.Aggregates.Wallet, WalletId>(context), IWalletRepository
{
    public async Task<Domain.Wallet.Aggregates.Wallet?> GetByUserIdAsync(
        UserId userId, CancellationToken ct = default)
        => await Context.Wallets
            .Include(w => w.Reservations.Where(r => r.Status == Domain.Wallet.Enums.WalletReservationStatus.Active))
            .FirstOrDefaultAsync(w => w.OwnerId == userId, ct);

    public async Task<Domain.Wallet.Aggregates.Wallet?> GetByUserIdForUpdateAsync(
        UserId userId, CancellationToken ct = default)
    {
        var walletId = await Context.Wallets
            .AsNoTracking()
            .Where(w => w.OwnerId == userId)
            .Select(w => w.Id)
            .FirstOrDefaultAsync(ct);

        if (walletId is null)
            return null;

        var wallet = await Context.Wallets
            .FromSql($"""
                SELECT "Wallets".*, "Wallets"."xmin" FROM "Wallets"
                WHERE "Id" = {walletId.Value}
                FOR UPDATE
                """)
            .SingleOrDefaultAsync(ct);

        if (wallet is null)
            return null;

        await Context.Entry(wallet).ReloadAsync(ct);
        await LoadActiveReservationsAsync(wallet, ct);
        return wallet;
    }

    public async Task<Domain.Wallet.Aggregates.Wallet?> GetWithDebitRequestAsync(
        UserId userId,
        WalletDebitRequestId requestId,
        CancellationToken ct = default)
    {
        var wallet = await GetByUserIdForUpdateAsync(userId, ct);
        if (wallet is null)
            return null;

        var trackedRequest = wallet.DebitRequests.FirstOrDefault(request => request.Id == requestId);
        if (trackedRequest is not null)
        {
            await Context.Entry(trackedRequest).ReloadAsync(ct);
        }
        else
        {
            await Context.Entry(wallet)
                .Collection(w => w.DebitRequests)
                .Query()
                .Where(request => request.Id == requestId)
                .LoadAsync(ct);
        }

        return wallet;
    }

    public async Task<bool> HasIdempotencyKeyAsync(
        UserId userId, string idempotencyKey, CancellationToken ct = default)
        => await Context.WalletLedgerEntries.AnyAsync(
            e => e.OwnerId == userId && e.IdempotencyKey == idempotencyKey, ct);

    public override void Update(Domain.Wallet.Aggregates.Wallet wallet)
    {
        var entry = Context.Entry(wallet);
        switch (entry.State)
        {
            case EntityState.Detached:
                Context.Wallets.Attach(wallet);
                Context.Entry(wallet).State = EntityState.Modified;
                break;

            case EntityState.Unchanged:
                entry.State = EntityState.Modified;
                break;
        }

        var balanceEntry = entry.Reference(w => w.Balance).TargetEntry;
        if (balanceEntry is { State: EntityState.Unchanged })
            balanceEntry.State = EntityState.Modified;
    }

    private async Task LoadActiveReservationsAsync(
        Domain.Wallet.Aggregates.Wallet wallet,
        CancellationToken ct)
    {
        foreach (var reservation in wallet.Reservations)
            await Context.Entry(reservation).ReloadAsync(ct);

        await Context.Entry(wallet)
            .Collection(w => w.Reservations)
            .Query()
            .Where(reservation => reservation.Status == Domain.Wallet.Enums.WalletReservationStatus.Active)
            .LoadAsync(ct);
    }
}
