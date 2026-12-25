using Application.Vendor.Features.Shared;

namespace Application.Vendor.Contracts;

public interface IVendorQueryService
{
    Task<VendorDto?> GetByIdAsync(Guid id, CancellationToken ct = default);

    Task<IReadOnlyList<VendorDto>> ListForUserAsync(Guid userId, CancellationToken ct = default);

    Task<IReadOnlyList<VendorDto>> ListAsync(string? status, string? search, CancellationToken ct = default);
}
