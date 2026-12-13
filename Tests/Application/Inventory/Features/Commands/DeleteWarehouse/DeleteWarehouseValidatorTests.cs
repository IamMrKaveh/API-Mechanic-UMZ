using Application.Inventory.Features.Commands.DeleteWarehouse;

namespace Tests.Application.Inventory.Features.Commands.DeleteWarehouse;

public class DeleteWarehouseValidatorTests
{
    private readonly DeleteWarehouseValidator _sut = new();

    [Fact]
    public void Validate_WithId_IsValid()
    {
        var result = _sut.Validate(new DeleteWarehouseCommand(Guid.NewGuid()));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyId_FailsOnId()
    {
        var result = _sut.Validate(new DeleteWarehouseCommand(Guid.Empty));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(DeleteWarehouseCommand.Id));
    }
}
