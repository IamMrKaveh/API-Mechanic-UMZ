using Domain.Purchase.ValueObjects;
using Domain.Variant.ValueObjects;

namespace Domain.Purchase.Entities;

public sealed class SupplierVariant : Entity<Guid>
{
    private SupplierVariant()
    { }

    public SupplierId SupplierId { get; private set; } = default!;
    public VariantId VariantId { get; private set; } = default!;
    public bool IsPrimary { get; private set; }
    public DateTime CreatedAt { get; private set; }

    public static SupplierVariant Create(
        SupplierId supplierId,
        VariantId variantId,
        bool isPrimary,
        DateTime now)
    {
        if (supplierId is null)
            throw new DomainException("تأمین‌کننده الزامی است.");

        if (variantId is null)
            throw new DomainException("واریانت الزامی است.");

        return new SupplierVariant
        {
            Id = Guid.NewGuid(),
            SupplierId = supplierId,
            VariantId = variantId,
            IsPrimary = isPrimary,
            CreatedAt = now
        };
    }

    public void SetPrimary(bool isPrimary) => IsPrimary = isPrimary;
}
