namespace Application.Vendor.Features.Shared;

public sealed record VendorMemberDto
{
    public Guid UserId { get; init; }
    public string Role { get; init; } = string.Empty;
    public DateTime AddedAt { get; init; }
}

public sealed record VendorDto
{
    public Guid Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string LegalName { get; init; } = string.Empty;
    public string TaxIdentifier { get; init; } = string.Empty;
    public string? EconomicCode { get; init; }
    public string Address { get; init; } = string.Empty;
    public string PostalCode { get; init; } = string.Empty;
    public string PhoneNumber { get; init; } = string.Empty;
    public string? Email { get; init; }
    public string Status { get; init; } = string.Empty;
    public string? ReviewNote { get; init; }
    public Guid? ReviewedBy { get; init; }
    public DateTime? ReviewedAt { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime? UpdatedAt { get; init; }
    public string? RowVersion { get; init; }
    public IReadOnlyList<VendorMemberDto> Members { get; init; } = [];
}
