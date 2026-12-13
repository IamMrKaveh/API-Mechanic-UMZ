using Application.Inventory.Features.Commands.RemoveStock;

namespace Tests.Application.Inventory.Features.Commands.RemoveStock;

public class RemoveStockValidatorTests
{
    private readonly RemoveStockValidator _sut = new();

    [Fact]
    public void Validate_WithValidData_IsValid()
    {
        var result = _sut.Validate(new RemoveStockCommand(Guid.NewGuid(), 2, "damage"));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyVariantId_FailsOnVariantId()
    {
        var result = _sut.Validate(new RemoveStockCommand(Guid.Empty, 2, "damage"));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(RemoveStockCommand.VariantId));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Validate_WithNonPositiveQuantity_FailsOnQuantity(int quantity)
    {
        var result = _sut.Validate(new RemoveStockCommand(Guid.NewGuid(), quantity, "damage"));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(RemoveStockCommand.Quantity));
    }

    [Fact]
    public void Validate_WithNotesLongerThan500Chars_FailsOnNotes()
    {
        var result = _sut.Validate(new RemoveStockCommand(Guid.NewGuid(), 2, new string('n', 501)));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(RemoveStockCommand.Notes));
    }
}
