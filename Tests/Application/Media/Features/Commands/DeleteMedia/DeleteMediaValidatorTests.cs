using Application.Media.Features.Commands.DeleteMedia;

namespace Tests.Application.Media.Features.Commands.DeleteMedia;

public class DeleteMediaValidatorTests
{
    private readonly DeleteMediaValidator _sut = new();

    [Fact]
    public void Validate_WithMediaId_IsValid()
    {
        var result = _sut.Validate(new DeleteMediaCommand(Guid.NewGuid()));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyMediaId_FailsOnMediaId()
    {
        var result = _sut.Validate(new DeleteMediaCommand(Guid.Empty));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(DeleteMediaCommand.MediaId));
    }
}
