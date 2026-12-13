using Application.Attribute.Features.Commands.UpdateAttributeValue;

namespace Tests.Application.Attribute.Features.Commands.UpdateAttributeValue;

public class UpdateAttributeValueValidatorTests
{
    private readonly UpdateAttributeValueValidator _sut = new();

    [Fact]
    public void Validate_WithIdAndValue_IsValid()
    {
        var result = _sut.Validate(new UpdateAttributeValueCommand(Guid.NewGuid(), "red", null, null, null, null));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyId_FailsOnId()
    {
        var result = _sut.Validate(new UpdateAttributeValueCommand(Guid.Empty, "red", null, null, null, null));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(UpdateAttributeValueCommand.Id));
    }

    [Fact]
    public void Validate_WithAllFieldsNull_Fails()
    {
        var result = _sut.Validate(new UpdateAttributeValueCommand(Guid.NewGuid(), null, null, null, null, null));

        result.IsValid.ShouldBeFalse();
    }

    [Fact]
    public void Validate_WithHexCodeLongerThan7Chars_FailsOnHexCode()
    {
        var result = _sut.Validate(new UpdateAttributeValueCommand(Guid.NewGuid(), null, null, "#1234567", null, null));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(UpdateAttributeValueCommand.HexCode));
    }

    [Fact]
    public void Validate_WithNegativeSortOrder_FailsOnSortOrder()
    {
        var result = _sut.Validate(new UpdateAttributeValueCommand(Guid.NewGuid(), null, null, null, -2, null));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(UpdateAttributeValueCommand.SortOrder));
    }
}
