using Application.Inventory.Features.Commands.CommitStockForOrder;

namespace Tests.Application.Inventory.Features.Commands.CommitStockForOrder;

public class CommitStockForOrderValidatorTests
{
    private readonly CommitStockForOrderValidator _sut = new();

    private static CommitStockForOrderCommand Valid() =>
        new([new OrderItemStockCommit(Guid.NewGuid(), 2, Guid.NewGuid())], "ORD-100");

    [Fact]
    public void Validate_WithValidData_IsValid()
    {
        var result = _sut.Validate(Valid());

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyItems_FailsOnItems()
    {
        var result = _sut.Validate(new CommitStockForOrderCommand([], "ORD-100"));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CommitStockForOrderCommand.Items));
    }

    [Fact]
    public void Validate_WithItemEmptyVariantId_FailsOnVariantId()
    {
        var command = new CommitStockForOrderCommand([new OrderItemStockCommit(Guid.Empty, 2, null)], "ORD-100");

        var result = _sut.Validate(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName.EndsWith(nameof(OrderItemStockCommit.VariantId)));
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void Validate_WithEmptyOrderNumber_FailsOnOrderNumber(string? orderNumber)
    {
        var result = _sut.Validate(Valid() with { OrderNumber = orderNumber! });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CommitStockForOrderCommand.OrderNumber));
    }

    [Fact]
    public void Validate_WithOrderNumberLongerThan50Chars_FailsOnOrderNumber()
    {
        var result = _sut.Validate(Valid() with { OrderNumber = new string('o', 51) });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CommitStockForOrderCommand.OrderNumber));
    }
}
