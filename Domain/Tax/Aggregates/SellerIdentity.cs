using Domain.Tax.ValueObjects;

namespace Domain.Tax.Aggregates;

public sealed class SellerIdentity : AggregateRoot<SellerIdentityId>
{
    public const string PlatformSellerKey = "platform";

    private SellerIdentity()
    { }

    public string SellerKey { get; private set; } = PlatformSellerKey;
    public string LegalName { get; private set; } = string.Empty;
    public string TaxIdentifier { get; private set; } = string.Empty;
    public string? EconomicCode { get; private set; }
    public string Address { get; private set; } = string.Empty;
    public string PostalCode { get; private set; } = string.Empty;
    public string PhoneNumber { get; private set; } = string.Empty;
    public string? Email { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public static SellerIdentity Create(
        string sellerKey,
        string legalName,
        string taxIdentifier,
        string? economicCode,
        string address,
        string postalCode,
        string phoneNumber,
        string? email,
        DateTime now)
    {
        if (string.IsNullOrWhiteSpace(sellerKey))
            throw new DomainException("کلید فروشنده الزامی است.");

        if (string.IsNullOrWhiteSpace(legalName))
            throw new DomainException("نام قانونی فروشنده الزامی است.");

        if (string.IsNullOrWhiteSpace(taxIdentifier))
            throw new DomainException("شناسه مالیاتی فروشنده الزامی است.");

        if (string.IsNullOrWhiteSpace(address))
            throw new DomainException("نشانی فروشنده الزامی است.");

        if (string.IsNullOrWhiteSpace(postalCode))
            throw new DomainException("کد پستی فروشنده الزامی است.");

        return new SellerIdentity
        {
            Id = SellerIdentityId.NewId(),
            SellerKey = sellerKey.Trim(),
            LegalName = legalName.Trim(),
            TaxIdentifier = taxIdentifier.Trim(),
            EconomicCode = economicCode?.Trim(),
            Address = address.Trim(),
            PostalCode = postalCode.Trim(),
            PhoneNumber = phoneNumber?.Trim() ?? string.Empty,
            Email = email?.Trim(),
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    public void Update(
        string legalName,
        string taxIdentifier,
        string? economicCode,
        string address,
        string postalCode,
        string phoneNumber,
        string? email,
        DateTime now)
    {
        if (string.IsNullOrWhiteSpace(legalName))
            throw new DomainException("نام قانونی فروشنده الزامی است.");

        if (string.IsNullOrWhiteSpace(taxIdentifier))
            throw new DomainException("شناسه مالیاتی فروشنده الزامی است.");

        LegalName = legalName.Trim();
        TaxIdentifier = taxIdentifier.Trim();
        EconomicCode = economicCode?.Trim();
        Address = address.Trim();
        PostalCode = postalCode.Trim();
        PhoneNumber = phoneNumber?.Trim() ?? string.Empty;
        Email = email?.Trim();
        UpdatedAt = now;
    }
}
