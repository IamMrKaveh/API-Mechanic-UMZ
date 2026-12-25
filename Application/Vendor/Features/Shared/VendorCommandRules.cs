using Application.Audit.Contracts;
using VendorAggregate = Domain.Vendor.Aggregates.Vendor;

namespace Application.Vendor.Features.Shared;

public static class VendorCommandRules
{
    public const string DisabledMessage = "قابلیت بازارچه فروشندگان غیرفعال است.";

    public static string? MapTaxIdentifierConstraint(string? constraintName) =>
        constraintName?.Contains("TaxIdentifier", StringComparison.Ordinal) == true
            ? "شناسه مالیاتی قبلاً برای فروشنده دیگری ثبت شده است."
            : null;

    public static string? MapMemberConstraint(string? constraintName) =>
        constraintName?.Contains("VendorMembers", StringComparison.Ordinal) == true
            ? "این کاربر قبلاً عضو فروشنده است."
            : null;

    public static Task LogAsync(
        IAuditService auditService,
        string action,
        VendorAggregate vendor,
        Guid actorId,
        string details,
        CancellationToken ct)
        => auditService.LogAsync(
            "Vendor",
            action,
            IpAddress.Unknown,
            Domain.User.ValueObjects.UserId.From(actorId),
            entityType: "Vendor",
            entityId: vendor.Id.Value.ToString(),
            details: details,
            ct: ct);
}
