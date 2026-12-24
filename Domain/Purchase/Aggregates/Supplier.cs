using Domain.Purchase.ValueObjects;

namespace Domain.Purchase.Aggregates;

public sealed class Supplier : AggregateRoot<SupplierId>
{
    private Supplier()
    { }

    public string Name { get; private set; } = string.Empty;
    public string? ContactName { get; private set; }
    public string? PhoneNumber { get; private set; }
    public string? Email { get; private set; }
    public int? LeadTimeDays { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public static Supplier Create(
        string name,
        string? contactName,
        string? phoneNumber,
        string? email,
        int? leadTimeDays,
        DateTime now)
    {
        Validate(name, leadTimeDays);

        return new Supplier
        {
            Id = SupplierId.NewId(),
            Name = name.Trim(),
            ContactName = contactName?.Trim(),
            PhoneNumber = phoneNumber?.Trim(),
            Email = email?.Trim(),
            LeadTimeDays = leadTimeDays,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    public void Update(
        string name,
        string? contactName,
        string? phoneNumber,
        string? email,
        int? leadTimeDays,
        DateTime now)
    {
        Validate(name, leadTimeDays);

        Name = name.Trim();
        ContactName = contactName?.Trim();
        PhoneNumber = phoneNumber?.Trim();
        Email = email?.Trim();
        LeadTimeDays = leadTimeDays;
        UpdatedAt = now;
        IncrementVersion();
    }

    public void Deactivate(DateTime now)
    {
        if (!IsActive)
            return;

        IsActive = false;
        UpdatedAt = now;
        IncrementVersion();
    }

    private static void Validate(string name, int? leadTimeDays)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("نام تأمین‌کننده الزامی است.");

        if (leadTimeDays is < 0)
            throw new DomainException("مدت تحویل نمی‌تواند منفی باشد.");
    }
}
