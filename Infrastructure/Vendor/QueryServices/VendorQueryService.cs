using Application.Vendor.Contracts;
using Application.Vendor.Features.Shared;
using Domain.Vendor.Enums;
using Domain.Vendor.ValueObjects;

namespace Infrastructure.Vendor.QueryServices;

public sealed class VendorQueryService(DBContext context) : IVendorQueryService
{
    private const int AdminListLimit = 200;

    public async Task<VendorDto?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var vendorId = VendorId.From(id);
        var row = await Project(context.Vendors.Where(v => v.Id == vendorId)).FirstOrDefaultAsync(ct);
        return row is null ? null : ToDto(row);
    }

    public async Task<IReadOnlyList<VendorDto>> ListForUserAsync(Guid userId, CancellationToken ct = default)
    {
        var rows = await Project(
            context.Vendors.Where(v => v.Members.Any(m => m.UserId == userId)))
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(ct);

        return rows.Select(ToDto).ToList();
    }

    public async Task<IReadOnlyList<VendorDto>> ListAsync(
        string? status,
        string? search,
        CancellationToken ct = default)
    {
        var query = context.Vendors.AsQueryable();

        if (!string.IsNullOrWhiteSpace(status) &&
            Enum.TryParse<VendorStatus>(status.Trim(), ignoreCase: true, out var parsed) &&
            Enum.IsDefined(parsed))
        {
            query = query.Where(v => v.Status == parsed);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            var pattern = $"%{term}%";
            query = query.Where(v =>
                EF.Functions.ILike(v.Name, pattern) ||
                EF.Functions.ILike(v.LegalName, pattern) ||
                v.TaxIdentifier.Contains(term));
        }

        var rows = await Project(query)
            .OrderByDescending(r => r.CreatedAt)
            .Take(AdminListLimit)
            .ToListAsync(ct);

        return rows.Select(ToDto).ToList();
    }

    private static IQueryable<VendorRow> Project(IQueryable<Domain.Vendor.Aggregates.Vendor> source)
        => source.Select(v => new VendorRow
        {
            Id = v.Id,
            Name = v.Name,
            LegalName = v.LegalName,
            TaxIdentifier = v.TaxIdentifier,
            EconomicCode = v.EconomicCode,
            Address = v.Address,
            PostalCode = v.PostalCode,
            PhoneNumber = v.PhoneNumber,
            Email = v.Email,
            Status = v.Status,
            ReviewNote = v.ReviewNote,
            ReviewedBy = v.ReviewedBy,
            ReviewedAt = v.ReviewedAt,
            CreatedAt = v.CreatedAt,
            UpdatedAt = v.UpdatedAt,
            RowVersion = EF.Property<byte[]>(v, "RowVersion"),
            Members = v.Members
                .Select(m => new VendorMemberRow
                {
                    UserId = m.UserId,
                    Role = m.Role,
                    AddedAt = m.AddedAt
                })
                .ToList()
        });

    private static VendorDto ToDto(VendorRow row) => new()
    {
        Id = row.Id.Value,
        Name = row.Name,
        LegalName = row.LegalName,
        TaxIdentifier = row.TaxIdentifier,
        EconomicCode = row.EconomicCode,
        Address = row.Address,
        PostalCode = row.PostalCode,
        PhoneNumber = row.PhoneNumber,
        Email = row.Email,
        Status = row.Status.ToString(),
        ReviewNote = row.ReviewNote,
        ReviewedBy = row.ReviewedBy,
        ReviewedAt = row.ReviewedAt,
        CreatedAt = row.CreatedAt,
        UpdatedAt = row.UpdatedAt,
        RowVersion = row.RowVersion is { Length: > 0 } ? Convert.ToBase64String(row.RowVersion) : null,
        Members = row.Members
            .OrderBy(m => m.Role)
            .Select(m => new VendorMemberDto
            {
                UserId = m.UserId,
                Role = m.Role.ToString(),
                AddedAt = m.AddedAt
            })
            .ToList()
    };

    private sealed class VendorMemberRow
    {
        public Guid UserId { get; init; }
        public VendorMemberRole Role { get; init; }
        public DateTime AddedAt { get; init; }
    }

    private sealed class VendorRow
    {
        public Domain.Vendor.ValueObjects.VendorId Id { get; init; } = default!;
        public string Name { get; init; } = string.Empty;
        public string LegalName { get; init; } = string.Empty;
        public string TaxIdentifier { get; init; } = string.Empty;
        public string? EconomicCode { get; init; }
        public string Address { get; init; } = string.Empty;
        public string PostalCode { get; init; } = string.Empty;
        public string PhoneNumber { get; init; } = string.Empty;
        public string? Email { get; init; }
        public VendorStatus Status { get; init; }
        public string? ReviewNote { get; init; }
        public Guid? ReviewedBy { get; init; }
        public DateTime? ReviewedAt { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? UpdatedAt { get; init; }
        public byte[]? RowVersion { get; init; }
        public List<VendorMemberRow> Members { get; init; } = [];
    }
}
