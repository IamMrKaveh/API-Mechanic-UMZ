using Application.Inventory.Features.Commands.AddStock;

namespace Tests.Application.Inventory.Features.Commands.AddStock;

public class AddStockValidatorTests
{
    private readonly AddStockValidator _sut = new();

    [Fact]
    public void Validate_WithValidData_IsValid()
    {
        var result = _sut.Validate(new AddStockCommand(Guid.NewGuid(), 5, "restock"));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyVariantId_FailsOnVariantId()
    {
        var result = _sut.Validate(new AddStockCommand(Guid.Empty, 5, "restock"));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(AddStockCommand.VariantId));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    public void Validate_WithNonPositiveQuantity_FailsOnQuantity(int quantity)
    {
        var result = _sut.Validate(new AddStockCommand(Guid.NewGuid(), quantity, "restock"));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(AddStockCommand.Quantity));
    }

    [Fact]
    public void Validate_WithNotesLongerThan500Chars_FailsOnNotes()
    {
        var result = _sut.Validate(new AddStockCommand(Guid.NewGuid(), 5, new string('n', 501)));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(AddStockCommand.Notes));
    }
}
