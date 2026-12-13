using Application.Attribute.Features.Commands.CreateAttributeValue;

namespace Tests.Application.Attribute.Features.Commands.CreateAttributeValue;

public class CreateAttributeValueValidatorTests
{
    private readonly CreateAttributeValueValidator _sut = new();

    private static CreateAttributeValueCommand Valid() =>
        new(Guid.NewGuid(), "red", "قرمز", "#FF0000", 1);

    [Fact]
    public void Validate_WithValidData_IsValid()
    {
        var result = _sut.Validate(Valid());

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyTypeId_FailsOnTypeId()
    {
        var result = _sut.Validate(Valid() with { TypeId = Guid.Empty });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateAttributeValueCommand.TypeId));
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void Validate_WithEmptyValue_FailsOnValue(string? value)
    {
        var result = _sut.Validate(Valid() with { Value = value! });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateAttributeValueCommand.Value));
    }

    [Fact]
    public void Validate_WithDisplayValueLongerThan200Chars_FailsOnDisplayValue()
    {
        var result = _sut.Validate(Valid() with { DisplayValue = new string('d', 201) });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateAttributeValueCommand.DisplayValue));
    }

    [Fact]
    public void Validate_WithHexCodeLongerThan7Chars_FailsOnHexCode()
    {
        var result = _sut.Validate(Valid() with { HexCode = "#1234567" });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateAttributeValueCommand.HexCode));
    }

    [Fact]
    public void Validate_WithNullHexCode_IsValid()
    {
        var result = _sut.Validate(Valid() with { HexCode = null });

        result.IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Validate_WithNegativeSortOrder_FailsOnSortOrder()
    {
        var result = _sut.Validate(Valid() with { SortOrder = -1 });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateAttributeValueCommand.SortOrder));
    }
}
