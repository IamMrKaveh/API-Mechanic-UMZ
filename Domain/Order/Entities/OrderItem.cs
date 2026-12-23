using Domain.Order.ValueObjects;
using Domain.Product.ValueObjects;
using Domain.Variant.ValueObjects;

namespace Domain.Order.Entities;

public sealed class OrderItem : Entity<OrderItemId>
{
    public string ProductName { get; private init; } = null!;
    public string Sku { get; private init; } = null!;
    public Money UnitPrice { get; private init; } = null!;
    public int Quantity { get; private init; }
    public Guid? CampaignId { get; private init; }
    public string? TaxCategoryName { get; private init; }
    public decimal TaxPercentage { get; private init; }
    public Money TaxAmount { get; private init; } = null!;

    public Order.Aggregates.Order Order { get; private init; } = default!;
    public OrderId OrderId { get; private init; } = default!;
    public Variant.Aggregates.ProductVariant Variant { get; private init; } = default!;
    public VariantId VariantId { get; private init; } = default!;
    public Product.Aggregates.Product Product { get; private init; } = default!;
    public ProductId ProductId { get; private init; } = default!;

    private OrderItem()
    { }

    private OrderItem(
        OrderItemId id,
        OrderId orderId,
        VariantId variantId,
        ProductId productId,
        string productName,
        string sku,
        Money unitPrice,
        int quantity,
        Guid? campaignId,
        string? taxCategoryName,
        decimal taxPercentage,
        Money taxAmount) : base(id)
    {
        OrderId = orderId;
        VariantId = variantId;
        ProductId = productId;
        ProductName = productName;
        Sku = sku;
        UnitPrice = unitPrice;
        Quantity = quantity;
        CampaignId = campaignId;
        TaxCategoryName = taxCategoryName;
        TaxPercentage = taxPercentage;
        TaxAmount = taxAmount;
    }

    internal static OrderItem FromSnapshot(OrderId orderId, OrderItemSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(snapshot.UnitPrice);

        return new OrderItem(
            OrderItemId.NewId(),
            orderId,
            snapshot.VariantId,
            snapshot.ProductId,
            snapshot.ProductName,
            snapshot.Sku,
            snapshot.UnitPrice.Copy(),
            snapshot.Quantity,
            snapshot.CampaignId,
            snapshot.TaxCategoryName,
            snapshot.TaxPercentage,
            snapshot.TaxAmount?.Copy() ?? Money.Zero(snapshot.UnitPrice.Currency));
    }

    public Money TotalPrice => UnitPrice.Multiply(Quantity);
}