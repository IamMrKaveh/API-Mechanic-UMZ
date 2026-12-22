using Domain.Security.Aggregates;
using Domain.Security.Interfaces;
using Domain.Security.ValueObjects;
using Domain.User.ValueObjects;

namespace Infrastructure.Security.Repositories;

public sealed class AdminPasskeyCredentialRepository(DBContext context) : IAdminPasskeyCredentialRepository
{
    public Task<AdminPasskeyCredential?> GetByIdAsync(
        AdminPasskeyCredentialId id,
        CancellationToken ct = default)
        => context.AdminPasskeyCredentials.FirstOrDefaultAsync(c => c.Id == id, ct);

    public Task<AdminPasskeyCredential?> GetByCredentialIdAsync(
        string credentialId,
        CancellationToken ct = default)
        => context.AdminPasskeyCredentials.FirstOrDefaultAsync(c => c.CredentialId == credentialId, ct);

    public async Task<IReadOnlyList<AdminPasskeyCredential>> ListByUserIdAsync(
        UserId userId,
        CancellationToken ct = default)
        => await context.AdminPasskeyCredentials
            .Where(c => c.UserId == userId)
            .OrderByDescending(c => c.CreatedAt)
            .ToListAsync(ct);

    public Task<int> CountByUserIdAsync(UserId userId, CancellationToken ct = default)
        => context.AdminPasskeyCredentials.CountAsync(c => c.UserId == userId, ct);

    public async Task AddAsync(AdminPasskeyCredential credential, CancellationToken ct = default)
        => await context.AdminPasskeyCredentials.AddAsync(credential, ct);

    public void Update(AdminPasskeyCredential credential)
        => context.AdminPasskeyCredentials.Update(credential);

    public void Remove(AdminPasskeyCredential credential)
        => context.AdminPasskeyCredentials.Remove(credential);
}
