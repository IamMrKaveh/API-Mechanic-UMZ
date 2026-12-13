using Application.Attribute.Features.Commands.CreateAttributeType;

namespace Tests.Application.Attribute.Features.Commands.CreateAttributeType;

public class CreateAttributeTypeValidatorTests
{
    private readonly CreateAttributeTypeValidator _sut = new();

    [Fact]
    public void Validate_WithValidData_IsValid()
    {
        var result = _sut.Validate(new CreateAttributeTypeCommand("Color", "رنگ", 1));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void Validate_WithEmptyName_FailsOnName(string? name)
    {
        var result = _sut.Validate(new CreateAttributeTypeCommand(name!, "رنگ", 1));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateAttributeTypeCommand.Name));
    }

    [Fact]
    public void Validate_WithNameLongerThan100Chars_FailsOnName()
    {
        var result = _sut.Validate(new CreateAttributeTypeCommand(new string('n', 101), "رنگ", 1));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateAttributeTypeCommand.Name));
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void Validate_WithEmptyDisplayName_FailsOnDisplayName(string? displayName)
    {
        var result = _sut.Validate(new CreateAttributeTypeCommand("Color", displayName!, 1));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateAttributeTypeCommand.DisplayName));
    }

    [Fact]
    public void Validate_WithNegativeSortOrder_FailsOnSortOrder()
    {
        var result = _sut.Validate(new CreateAttributeTypeCommand("Color", "رنگ", -1));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateAttributeTypeCommand.SortOrder));
    }
}
