using Domain.Vendor.ValueObjects;
using VendorAggregate = Domain.Vendor.Aggregates.Vendor;

namespace Domain.Vendor.Interfaces;

public interface IVendorRepository
{
    Task<VendorAggregate?> GetByIdAsync(VendorId id, CancellationToken ct = default);

    Task<bool> TaxIdentifierExistsAsync(string taxIdentifier, VendorId? excludeId = null, CancellationToken ct = default);

    Task<bool> OwnerHasVendorAsync(Guid userId, CancellationToken ct = default);

    Task AddAsync(VendorAggregate vendor, CancellationToken ct = default);

    void Update(VendorAggregate vendor, byte[]? rowVersion = null);

    byte[]? GetRowVersion(VendorAggregate vendor);
}
