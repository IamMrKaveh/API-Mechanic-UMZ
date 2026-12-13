using Application.Media.Features.Commands.SetPrimaryMedia;

namespace Tests.Application.Media.Features.Commands.SetPrimaryMedia;

public class SetPrimaryMediaValidatorTests
{
    private readonly SetPrimaryMediaValidator _sut = new();

    [Fact]
    public void Validate_WithMediaId_IsValid()
    {
        var result = _sut.Validate(new SetPrimaryMediaCommand(Guid.NewGuid()));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyMediaId_FailsOnMediaId()
    {
        var result = _sut.Validate(new SetPrimaryMediaCommand(Guid.Empty));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(SetPrimaryMediaCommand.MediaId));
    }
}
