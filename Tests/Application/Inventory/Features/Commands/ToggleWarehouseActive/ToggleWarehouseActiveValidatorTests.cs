using Application.Inventory.Features.Commands.ToggleWarehouseActive;

namespace Tests.Application.Inventory.Features.Commands.ToggleWarehouseActive;

public class ToggleWarehouseActiveValidatorTests
{
    private readonly ToggleWarehouseActiveValidator _sut = new();

    [Fact]
    public void Validate_WithId_IsValid()
    {
        var result = _sut.Validate(new ToggleWarehouseActiveCommand(Guid.NewGuid(), true));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyId_FailsOnId()
    {
        var result = _sut.Validate(new ToggleWarehouseActiveCommand(Guid.Empty, true));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(ToggleWarehouseActiveCommand.Id));
    }
}
