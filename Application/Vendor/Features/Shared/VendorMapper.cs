using Domain.Vendor.Entities;
using VendorAggregate = Domain.Vendor.Aggregates.Vendor;

namespace Application.Vendor.Features.Shared;

public static class VendorMapper
{
    public static VendorDto ToDto(VendorAggregate vendor, byte[]? rowVersion) => new()
    {
        Id = vendor.Id.Value,
        Name = vendor.Name,
        LegalName = vendor.LegalName,
        TaxIdentifier = vendor.TaxIdentifier,
        EconomicCode = vendor.EconomicCode,
        Address = vendor.Address,
        PostalCode = vendor.PostalCode,
        PhoneNumber = vendor.PhoneNumber,
        Email = vendor.Email,
        Status = vendor.Status.ToString(),
        ReviewNote = vendor.ReviewNote,
        ReviewedBy = vendor.ReviewedBy,
        ReviewedAt = vendor.ReviewedAt,
        CreatedAt = vendor.CreatedAt,
        UpdatedAt = vendor.UpdatedAt,
        RowVersion = rowVersion is { Length: > 0 } ? Convert.ToBase64String(rowVersion) : null,
        Members = vendor.Members.Select(ToDto).ToList()
    };

    public static VendorMemberDto ToDto(VendorMember member) => new()
    {
        UserId = member.UserId,
        Role = member.Role.ToString(),
        AddedAt = member.AddedAt
    };
}
