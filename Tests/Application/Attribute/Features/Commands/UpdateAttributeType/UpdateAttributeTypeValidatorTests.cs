using Application.Attribute.Features.Commands.UpdateAttributeType;

namespace Tests.Application.Attribute.Features.Commands.UpdateAttributeType;

public class UpdateAttributeTypeValidatorTests
{
    private readonly UpdateAttributeTypeValidator _sut = new();

    [Fact]
    public void Validate_WithIdAndName_IsValid()
    {
        var result = _sut.Validate(new UpdateAttributeTypeCommand(Guid.NewGuid(), "Color", null, null, null));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyId_FailsOnId()
    {
        var result = _sut.Validate(new UpdateAttributeTypeCommand(Guid.Empty, "Color", null, null, null));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(UpdateAttributeTypeCommand.Id));
    }

    [Fact]
    public void Validate_WithAllFieldsNull_Fails()
    {
        var result = _sut.Validate(new UpdateAttributeTypeCommand(Guid.NewGuid(), null, null, null, null));

        result.IsValid.ShouldBeFalse();
    }

    [Fact]
    public void Validate_WithOnlyIsActive_IsValid()
    {
        var result = _sut.Validate(new UpdateAttributeTypeCommand(Guid.NewGuid(), null, null, null, false));

        result.IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Validate_WithNameLongerThan100Chars_FailsOnName()
    {
        var result = _sut.Validate(new UpdateAttributeTypeCommand(Guid.NewGuid(), new string('n', 101), null, null, null));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(UpdateAttributeTypeCommand.Name));
    }

    [Fact]
    public void Validate_WithNegativeSortOrder_FailsOnSortOrder()
    {
        var result = _sut.Validate(new UpdateAttributeTypeCommand(Guid.NewGuid(), null, null, -1, null));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(UpdateAttributeTypeCommand.SortOrder));
    }
}
