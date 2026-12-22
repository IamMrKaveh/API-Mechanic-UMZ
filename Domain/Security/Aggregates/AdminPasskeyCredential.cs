using Domain.Security.ValueObjects;
using Domain.User.ValueObjects;

namespace Domain.Security.Aggregates;

public sealed class AdminPasskeyCredential : AggregateRoot<AdminPasskeyCredentialId>
{
    private const int MaxCredentialIdLength = 512;
    private const int MaxNameLength = 100;

    private AdminPasskeyCredential()
    { }

    public UserId UserId { get; private set; } = default!;
    public string CredentialId { get; private set; } = string.Empty;
    public byte[] PublicKey { get; private set; } = [];
    public uint SignCount { get; private set; }
    public Guid AaGuid { get; private set; }
    public string Name { get; private set; } = string.Empty;
    public DateTime CreatedAt { get; private set; }
    public DateTime? LastUsedAt { get; private set; }

    public static AdminPasskeyCredential Create(
        UserId userId,
        string credentialId,
        byte[] publicKey,
        uint signCount,
        Guid aaGuid,
        string? name,
        DateTime now)
    {
        Guard.Against.Null(userId, nameof(userId));

        if (string.IsNullOrWhiteSpace(credentialId) || credentialId.Length > MaxCredentialIdLength)
            throw new DomainException("شناسه کلید دسترسی نامعتبر است.");
        if (publicKey is null || publicKey.Length == 0)
            throw new DomainException("کلید عمومی کلید دسترسی نامعتبر است.");

        var normalizedName = string.IsNullOrWhiteSpace(name) ? "کلید دسترسی" : name.Trim();
        if (normalizedName.Length > MaxNameLength)
            throw new DomainException("نام کلید دسترسی بیش از حد طولانی است.");

        return new AdminPasskeyCredential
        {
            Id = AdminPasskeyCredentialId.NewId(),
            UserId = userId,
            CredentialId = credentialId.Trim(),
            PublicKey = publicKey,
            SignCount = signCount,
            AaGuid = aaGuid,
            Name = normalizedName,
            CreatedAt = now
        };
    }

    public void RecordSuccessfulAssertion(uint signCount, DateTime now)
    {
        if (signCount < SignCount)
            throw new DomainException("شمارنده امضای کلید دسترسی کاهش یافته است.");

        SignCount = signCount;
        LastUsedAt = now;
    }
}
