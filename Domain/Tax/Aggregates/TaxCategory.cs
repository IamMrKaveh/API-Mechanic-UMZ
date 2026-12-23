using Domain.Tax.ValueObjects;

namespace Domain.Tax.Aggregates;

public sealed class TaxCategory : AggregateRoot<TaxCategoryId>
{
    private TaxCategory()
    { }

    public string Name { get; private set; } = string.Empty;
    public string? Description { get; private set; }
    public bool IsDefault { get; private set; }
    public bool IsActive { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public static TaxCategory Create(
        string name,
        string? description,
        bool isDefault,
        DateTime now)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new DomainException("نام دسته‌بندی مالیاتی الزامی است.");

        return new TaxCategory
        {
            Id = TaxCategoryId.NewId(),
            Name = name.Trim(),
            Description = description?.Trim(),
            IsDefault = isDefault,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    public void ClearDefault(DateTime now)
    {
        IsDefault = false;
        UpdatedAt = now;
    }
}
