using Domain.Security.Aggregates;
using Domain.Security.ValueObjects;
using Domain.User.ValueObjects;

namespace Domain.Security.Interfaces;

public interface IAdminPasskeyCredentialRepository
{
    Task<AdminPasskeyCredential?> GetByIdAsync(
        AdminPasskeyCredentialId id,
        CancellationToken ct = default);

    Task<AdminPasskeyCredential?> GetByCredentialIdAsync(
        string credentialId,
        CancellationToken ct = default);

    Task<IReadOnlyList<AdminPasskeyCredential>> ListByUserIdAsync(
        UserId userId,
        CancellationToken ct = default);

    Task<int> CountByUserIdAsync(
        UserId userId,
        CancellationToken ct = default);

    Task AddAsync(AdminPasskeyCredential credential, CancellationToken ct = default);

    void Update(AdminPasskeyCredential credential);

    void Remove(AdminPasskeyCredential credential);
}
