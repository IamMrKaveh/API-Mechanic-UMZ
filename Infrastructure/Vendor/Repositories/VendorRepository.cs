using Domain.Vendor.Enums;
using Domain.Vendor.Interfaces;
using Domain.Vendor.ValueObjects;
using VendorAggregate = Domain.Vendor.Aggregates.Vendor;

namespace Infrastructure.Vendor.Repositories;

public sealed class VendorRepository(DBContext context) : IVendorRepository
{
    public Task<VendorAggregate?> GetByIdAsync(VendorId id, CancellationToken ct = default)
        => context.Vendors
            .Include(v => v.Members)
            .FirstOrDefaultAsync(v => v.Id == id, ct);

    public Task<bool> TaxIdentifierExistsAsync(
        string taxIdentifier,
        VendorId? excludeId = null,
        CancellationToken ct = default)
    {
        var query = context.Vendors.AsNoTracking().Where(v => v.TaxIdentifier == taxIdentifier);
        if (excludeId is not null)
            query = query.Where(v => v.Id != excludeId);

        return query.AnyAsync(ct);
    }

    public Task<bool> OwnerHasVendorAsync(Guid userId, CancellationToken ct = default)
        => context.Vendors.AnyAsync(
            v => v.Members.Any(m => m.UserId == userId && m.Role == VendorMemberRole.Owner),
            ct);

    public async Task AddAsync(VendorAggregate vendor, CancellationToken ct = default)
        => await context.Vendors.AddAsync(vendor, ct);

    public void Update(VendorAggregate vendor, byte[]? rowVersion = null)
    {
        context.Vendors.Update(vendor);

        if (rowVersion is { Length: > 0 })
            context.Entry(vendor).Property<byte[]>("RowVersion").OriginalValue = rowVersion;
    }

    public byte[]? GetRowVersion(VendorAggregate vendor)
        => context.Entry(vendor).Property<byte[]>("RowVersion").CurrentValue;
}
