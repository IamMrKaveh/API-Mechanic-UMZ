using Domain.Vendor.Entities;
using Domain.Vendor.Enums;
using Domain.Vendor.ValueObjects;
using SharedKernel.Extensions;

namespace Domain.Vendor.Aggregates;

public sealed class Vendor : AggregateRoot<VendorId>, ISoftDeletable, IAuditable
{
    public const int NameMaxLength = 150;
    public const int LegalNameMaxLength = 200;
    public const int TaxIdentifierMaxLength = 64;
    public const int EconomicCodeMaxLength = 64;
    public const int AddressMaxLength = 500;
    public const int PostalCodeMaxLength = 20;
    public const int PhoneNumberMaxLength = 30;
    public const int EmailMaxLength = 200;
    public const int ReviewNoteMaxLength = 500;

    private readonly List<VendorMember> _members = [];

    private Vendor()
    { }

    public string Name { get; private set; } = string.Empty;
    public string LegalName { get; private set; } = string.Empty;
    public string TaxIdentifier { get; private set; } = string.Empty;
    public string? EconomicCode { get; private set; }
    public string Address { get; private set; } = string.Empty;
    public string PostalCode { get; private set; } = string.Empty;
    public string PhoneNumber { get; private set; } = string.Empty;
    public string? Email { get; private set; }
    public VendorStatus Status { get; private set; }
    public string? ReviewNote { get; private set; }
    public Guid? ReviewedBy { get; private set; }
    public DateTime? ReviewedAt { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }
    public bool IsDeleted { get; private set; }
    public DateTime? DeletedAt { get; private set; }
    public Guid? DeletedBy { get; private set; }
    public IReadOnlyList<VendorMember> Members => _members.AsReadOnly();

    public static Vendor Create(
        string name,
        string legalName,
        string taxIdentifier,
        string? economicCode,
        string address,
        string postalCode,
        string phoneNumber,
        string? email,
        Guid ownerUserId,
        DateTime now)
    {
        ValidateProfile(name, legalName, taxIdentifier, economicCode, address, postalCode, phoneNumber, email);

        if (ownerUserId == Guid.Empty)
            throw new DomainException("شناسه مالک فروشنده الزامی است.");

        var vendor = new Vendor
        {
            Id = VendorId.NewId(),
            Status = VendorStatus.Pending,
            CreatedAt = now,
            UpdatedAt = now
        };

        vendor.ApplyProfile(name, legalName, taxIdentifier, economicCode, address, postalCode, phoneNumber, email);
        vendor._members.Add(VendorMember.Create(vendor.Id, ownerUserId, VendorMemberRole.Owner, now));

        return vendor;
    }

    public void UpdateProfile(
        string name,
        string legalName,
        string taxIdentifier,
        string? economicCode,
        string address,
        string postalCode,
        string phoneNumber,
        string? email,
        DateTime now)
    {
        if (Status is not (VendorStatus.Pending or VendorStatus.Rejected))
            throw new DomainException("فقط درخواست در وضعیت در انتظار یا ردشده قابل ویرایش است.");

        ValidateProfile(name, legalName, taxIdentifier, economicCode, address, postalCode, phoneNumber, email);
        ApplyProfile(name, legalName, taxIdentifier, economicCode, address, postalCode, phoneNumber, email);
        Status = VendorStatus.Pending;
        ReviewNote = null;
        ReviewedBy = null;
        ReviewedAt = null;
        Touch(now);
    }

    public void Approve(Guid reviewerId, string? note, DateTime now)
    {
        EnsureReviewer(reviewerId);

        if (Status != VendorStatus.Pending)
            throw new DomainException("فقط درخواست در انتظار تأیید قابل تأیید است.");

        var noteText = Optional(note, ReviewNoteMaxLength, "یادداشت بازبینی");

        Status = VendorStatus.Approved;
        ReviewNote = noteText;
        ReviewedBy = reviewerId;
        ReviewedAt = now;
        Touch(now);
    }

    public void Reject(Guid reviewerId, string reason, DateTime now)
    {
        EnsureReviewer(reviewerId);

        if (Status != VendorStatus.Pending)
            throw new DomainException("فقط درخواست در انتظار تأیید قابل رد است.");

        var noteText = RequiredReason(reason);

        Status = VendorStatus.Rejected;
        ReviewNote = noteText;
        ReviewedBy = reviewerId;
        ReviewedAt = now;
        Touch(now);
    }

    public void Suspend(Guid reviewerId, string reason, DateTime now)
    {
        EnsureReviewer(reviewerId);

        if (Status != VendorStatus.Approved)
            throw new DomainException("فقط فروشنده تأییدشده قابل تعلیق است.");

        var noteText = RequiredReason(reason);

        Status = VendorStatus.Suspended;
        ReviewNote = noteText;
        ReviewedBy = reviewerId;
        ReviewedAt = now;
        Touch(now);
    }

    public void AddMember(Guid userId, DateTime now)
    {
        if (Status is VendorStatus.Rejected or VendorStatus.Suspended)
            throw new DomainException("در وضعیت فعلی فروشنده امکان افزودن عضو وجود ندارد.");

        if (userId == Guid.Empty)
            throw new DomainException("شناسه کاربر عضو الزامی است.");

        if (_members.Any(m => m.UserId == userId))
            throw new DomainException("این کاربر قبلاً عضو فروشنده است.");

        _members.Add(VendorMember.Create(Id, userId, VendorMemberRole.Member, now));
        Touch(now);
    }

    public void RemoveMember(Guid userId, DateTime now)
    {
        var member = _members.FirstOrDefault(m => m.UserId == userId)
            ?? throw new DomainException("عضو موردنظر در فروشنده یافت نشد.");

        if (member.Role == VendorMemberRole.Owner)
            throw new DomainException("مالک فروشنده قابل حذف نیست.");

        _members.Remove(member);
        Touch(now);
    }

    public bool IsMember(Guid userId) => _members.Any(m => m.UserId == userId);

    public bool IsOwner(Guid userId) =>
        _members.Any(m => m.UserId == userId && m.Role == VendorMemberRole.Owner);

    public static string NormalizeTaxIdentifier(string value) =>
        PersianTextNormalizer.NormalizeDigitsToLatin(value?.Trim() ?? string.Empty);

    private void ApplyProfile(
        string name,
        string legalName,
        string taxIdentifier,
        string? economicCode,
        string address,
        string postalCode,
        string phoneNumber,
        string? email)
    {
        Name = PersianTextNormalizer.Normalize(name);
        LegalName = PersianTextNormalizer.Normalize(legalName);
        TaxIdentifier = NormalizeTaxIdentifier(taxIdentifier);
        EconomicCode = Optional(economicCode, EconomicCodeMaxLength, "کد اقتصادی");
        Address = PersianTextNormalizer.Normalize(address);
        PostalCode = PersianTextNormalizer.NormalizeDigitsToLatin(postalCode.Trim());
        PhoneNumber = PersianTextNormalizer.NormalizeDigitsToLatin(phoneNumber.Trim());
        Email = Optional(email, EmailMaxLength, "ایمیل")?.ToLowerInvariant();
    }

    private static void ValidateProfile(
        string name,
        string legalName,
        string taxIdentifier,
        string? economicCode,
        string address,
        string postalCode,
        string phoneNumber,
        string? email)
    {
        RequireText(name, NameMaxLength, "نام فروشنده");
        RequireText(legalName, LegalNameMaxLength, "نام قانونی فروشنده");
        RequireText(NormalizeTaxIdentifier(taxIdentifier), TaxIdentifierMaxLength, "شناسه مالیاتی");
        Optional(economicCode, EconomicCodeMaxLength, "کد اقتصادی");
        RequireText(address, AddressMaxLength, "نشانی فروشنده");
        RequireText(postalCode, PostalCodeMaxLength, "کد پستی");
        RequireText(phoneNumber, PhoneNumberMaxLength, "شماره تماس");
        Optional(email, EmailMaxLength, "ایمیل");
    }

    private static void RequireText(string? value, int maxLength, string label)
    {
        if (string.IsNullOrWhiteSpace(value))
            throw new DomainException($"{label} الزامی است.");

        if (value.Trim().Length > maxLength)
            throw new DomainException($"{label} نمی‌تواند بیش از {maxLength} کاراکتر باشد.");
    }

    private static string? Optional(string? value, int maxLength, string label)
    {
        if (string.IsNullOrWhiteSpace(value))
            return null;

        var trimmed = value.Trim();
        if (trimmed.Length > maxLength)
            throw new DomainException($"{label} نمی‌تواند بیش از {maxLength} کاراکتر باشد.");

        return trimmed;
    }

    private static string RequiredReason(string reason)
    {
        if (string.IsNullOrWhiteSpace(reason))
            throw new DomainException("دلیل این تصمیم الزامی است.");

        if (reason.Trim().Length > ReviewNoteMaxLength)
            throw new DomainException($"یادداشت بازبینی نمی‌تواند بیش از {ReviewNoteMaxLength} کاراکتر باشد.");

        return reason.Trim();
    }

    private static void EnsureReviewer(Guid reviewerId)
    {
        if (reviewerId == Guid.Empty)
            throw new DomainException("شناسه بازبین الزامی است.");
    }

    private void Touch(DateTime now)
    {
        UpdatedAt = now;
        IncrementVersion();
    }
}
