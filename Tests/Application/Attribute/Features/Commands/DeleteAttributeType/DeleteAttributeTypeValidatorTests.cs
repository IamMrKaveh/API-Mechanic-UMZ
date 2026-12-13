using Application.Attribute.Features.Commands.DeleteAttributeType;

namespace Tests.Application.Attribute.Features.Commands.DeleteAttributeType;

public class DeleteAttributeTypeValidatorTests
{
    private readonly DeleteAttributeTypeValidator _sut = new();

    [Fact]
    public void Validate_WithId_IsValid()
    {
        var result = _sut.Validate(new DeleteAttributeTypeCommand(Guid.NewGuid()));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyId_FailsOnId()
    {
        var result = _sut.Validate(new DeleteAttributeTypeCommand(Guid.Empty));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(DeleteAttributeTypeCommand.Id));
    }
}
