using Application.Inventory.Features.Commands.SetDefaultWarehouse;

namespace Tests.Application.Inventory.Features.Commands.SetDefaultWarehouse;

public class SetDefaultWarehouseValidatorTests
{
    private readonly SetDefaultWarehouseValidator _sut = new();

    [Fact]
    public void Validate_WithId_IsValid()
    {
        var result = _sut.Validate(new SetDefaultWarehouseCommand(Guid.NewGuid()));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyId_FailsOnId()
    {
        var result = _sut.Validate(new SetDefaultWarehouseCommand(Guid.Empty));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(SetDefaultWarehouseCommand.Id));
    }
}
