using Application.Inventory.Features.Commands.BulkStockIn;

namespace Tests.Application.Inventory.Features.Commands.BulkStockIn;

public class BulkStockInValidatorTests
{
    private readonly BulkStockInValidator _sut = new();

    private static BulkStockInCommand Valid() =>
        new([new BulkStockInItem(Guid.NewGuid(), 3, "REF-1")], "initial stock");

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
        var result = _sut.Validate(new BulkStockInCommand([], "initial stock"));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(BulkStockInCommand.Items));
    }

    [Fact]
    public void Validate_WithItemEmptyVariantId_FailsOnVariantId()
    {
        var command = new BulkStockInCommand([new BulkStockInItem(Guid.Empty, 3, null)], "initial stock");

        var result = _sut.Validate(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName.EndsWith(nameof(BulkStockInItem.VariantId)));
    }

    [Fact]
    public void Validate_WithItemZeroQuantity_FailsOnQuantity()
    {
        var command = new BulkStockInCommand([new BulkStockInItem(Guid.NewGuid(), 0, null)], "initial stock");

        var result = _sut.Validate(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName.EndsWith(nameof(BulkStockInItem.Quantity)));
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void Validate_WithEmptyReason_FailsOnReason(string? reason)
    {
        var result = _sut.Validate(Valid() with { Reason = reason! });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(BulkStockInCommand.Reason));
    }
}
