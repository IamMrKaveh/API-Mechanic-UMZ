using Application.Order.Mapping;
using Domain.Order.ValueObjects;
using SharedKernel.Exceptions;

namespace Tests.Application.Order.Mapping;

public class OrderStatusTransitionResolverTests
{
    [Theory]
    [InlineData("Paid", new[] { "Processing", "Refunded" })]
    [InlineData("Processing", new[] { "Shipped" })]
    [InlineData("Shipped", new[] { "Delivered", "Returned" })]
    [InlineData("Created", new[] { "Pending" })]
    [InlineData("Reserved", new[] { "Pending" })]
    [InlineData("Failed", new[] { "Pending" })]
    [InlineData("Delivered", new[] { "Returned", "Refunded" })]
    [InlineData("Returned", new[] { "Refunded" })]
    public void GetAllowedTransitions_ForTransitionalStatuses_ReturnsNextStep(string status, string[] expected)
    {
        var result = OrderStatusTransitionResolver.GetAllowedTransitions(OrderStatusValue.From(status));

        result.ShouldBe(expected);
    }

    [Theory]
    [InlineData("Pending")]
    [InlineData("Cancelled")]
    [InlineData("Refunded")]
    [InlineData("Expired")]
    public void GetAllowedTransitions_ForTerminalOrInitialStatuses_ReturnsEmpty(string status)
    {
        var result = OrderStatusTransitionResolver.GetAllowedTransitions(OrderStatusValue.From(status));

        result.ShouldNotBeNull();
        result.ShouldBeEmpty();
    }

    [Fact]
    public void GetAllowedTransitions_WhenStatusIsNull_ReturnsEmpty()
    {
        var result = OrderStatusTransitionResolver.GetAllowedTransitions(null!);

        result.ShouldNotBeNull();
        result.ShouldBeEmpty();
    }

    [Fact]
    public void GetAllowedTransitions_IsCaseInsensitive()
    {
        var lower = OrderStatusTransitionResolver.GetAllowedTransitions(OrderStatusValue.From("paid"));
        var upper = OrderStatusTransitionResolver.GetAllowedTransitions(OrderStatusValue.From("PAID"));

        lower.ShouldBe(new[] { "Processing", "Refunded" });
        upper.ShouldBe(new[] { "Processing", "Refunded" });
    }

    [Fact]
    public void GetAllowedTransitions_ForUnknownStatusValue_ThrowsFromFactory()
    {
        Should.Throw<DomainException>(() => OrderStatusValue.From("NonExistent"));
    }

    [Theory]
    [InlineData("Created", "Pending")]
    [InlineData("Reserved", "Pending")]
    [InlineData("Pending", "")]
    [InlineData("Failed", "Pending")]
    [InlineData("Paid", "Processing,Refunded")]
    [InlineData("Processing", "Shipped")]
    [InlineData("Shipped", "Delivered,Returned")]
    [InlineData("Delivered", "Returned,Refunded")]
    [InlineData("Cancelled", "")]
    [InlineData("Returned", "Refunded")]
    [InlineData("Refunded", "")]
    [InlineData("Expired", "")]
    public void GetAllowedTransitions_ForEveryCanonicalStatus_ReturnsAdminAllowedTransitions(
        string status,
        string expectedCsv)
    {
        var result = OrderStatusTransitionResolver.GetAllowedTransitions(OrderStatusValue.From(status));

        if (expectedCsv.Length == 0)
            result.ShouldBeEmpty();
        else
            result.ShouldBe(expectedCsv.Split(','));
    }
}
