using Application.Inventory.Features.Commands.CreateWarehouse;

namespace Tests.Application.Inventory.Features.Commands.CreateWarehouse;

public class CreateWarehouseValidatorTests
{
    private readonly CreateWarehouseValidator _sut = new();

    private static CreateWarehouseCommand Valid() =>
        new("WH-01", "Main Warehouse", "Tehran", "Street 1", "02112345678", 1, false);

    [Fact]
    public void Validate_WithValidData_IsValid()
    {
        var result = _sut.Validate(Valid());

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Theory]
    [InlineData("")]
    [InlineData("wh-01")]
    [InlineData("WH 01")]
    [InlineData("WH.01")]
    public void Validate_WithInvalidCodeFormat_FailsOnCode(string code)
    {
        var result = _sut.Validate(Valid() with { Code = code });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateWarehouseCommand.Code));
    }

    [Fact]
    public void Validate_WithCodeLongerThan50Chars_FailsOnCode()
    {
        var result = _sut.Validate(Valid() with { Code = new string('A', 51) });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateWarehouseCommand.Code));
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void Validate_WithEmptyName_FailsOnName(string? name)
    {
        var result = _sut.Validate(Valid() with { Name = name! });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateWarehouseCommand.Name));
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void Validate_WithEmptyCity_FailsOnCity(string? city)
    {
        var result = _sut.Validate(Valid() with { City = city! });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateWarehouseCommand.City));
    }

    [Fact]
    public void Validate_WithAddressLongerThan500Chars_FailsOnAddress()
    {
        var result = _sut.Validate(Valid() with { Address = new string('a', 501) });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateWarehouseCommand.Address));
    }

    [Fact]
    public void Validate_WithPhoneLongerThan20Chars_FailsOnPhone()
    {
        var result = _sut.Validate(Valid() with { Phone = new string('1', 21) });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateWarehouseCommand.Phone));
    }

    [Fact]
    public void Validate_WithNegativePriority_FailsOnPriority()
    {
        var result = _sut.Validate(Valid() with { Priority = -1 });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateWarehouseCommand.Priority));
    }
}
