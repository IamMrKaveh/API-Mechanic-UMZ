using Application.Inventory.Features.Commands.UpdateWarehouse;

namespace Tests.Application.Inventory.Features.Commands.UpdateWarehouse;

public class UpdateWarehouseValidatorTests
{
    private readonly UpdateWarehouseValidator _sut = new();

    private static UpdateWarehouseCommand Valid() =>
        new(Guid.NewGuid(), "Main Warehouse", "Tehran", "Street 1", "02112345678", 1);

    [Fact]
    public void Validate_WithValidData_IsValid()
    {
        var result = _sut.Validate(Valid());

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyId_FailsOnId()
    {
        var result = _sut.Validate(Valid() with { Id = Guid.Empty });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(UpdateWarehouseCommand.Id));
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void Validate_WithEmptyName_FailsOnName(string? name)
    {
        var result = _sut.Validate(Valid() with { Name = name! });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(UpdateWarehouseCommand.Name));
    }

    [Fact]
    public void Validate_WithNegativePriority_FailsOnPriority()
    {
        var result = _sut.Validate(Valid() with { Priority = -1 });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(UpdateWarehouseCommand.Priority));
    }
}
