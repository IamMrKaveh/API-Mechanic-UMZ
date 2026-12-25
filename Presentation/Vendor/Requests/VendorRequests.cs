namespace Presentation.Vendor.Requests;

public sealed record SubmitVendorApplicationRequest(
    string Name,
    string LegalName,
    string TaxIdentifier,
    string? EconomicCode,
    string Address,
    string PostalCode,
    string PhoneNumber,
    string? Email);

public sealed record UpdateVendorApplicationRequest(
    string Name,
    string LegalName,
    string TaxIdentifier,
    string? EconomicCode,
    string Address,
    string PostalCode,
    string PhoneNumber,
    string? Email);

public sealed record ApproveVendorRequest(string? Note);

public sealed record RejectVendorRequest(string Reason);

public sealed record SuspendVendorRequest(string Reason);

public sealed record AddVendorMemberRequest(Guid UserId);
