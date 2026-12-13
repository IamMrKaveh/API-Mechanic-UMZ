using Application.Attribute.Features.Commands.DeleteAttributeValue;

namespace Tests.Application.Attribute.Features.Commands.DeleteAttributeValue;

public class DeleteAttributeValueValidatorTests
{
    private readonly DeleteAttributeValueValidator _sut = new();

    [Fact]
    public void Validate_WithId_IsValid()
    {
        var result = _sut.Validate(new DeleteAttributeValueCommand(Guid.NewGuid()));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyId_FailsOnId()
    {
        var result = _sut.Validate(new DeleteAttributeValueCommand(Guid.Empty));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(DeleteAttributeValueCommand.Id));
    }
}
