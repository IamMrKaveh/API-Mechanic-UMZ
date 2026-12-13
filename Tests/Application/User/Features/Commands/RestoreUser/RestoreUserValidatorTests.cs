using Application.User.Features.Commands.RestoreUser;

namespace Tests.Application.User.Features.Commands.RestoreUser;

public class RestoreUserValidatorTests
{
    private readonly RestoreUserValidator _sut = new();

    [Fact]
    public void Validate_WithId_IsValid()
    {
        var result = _sut.Validate(new RestoreUserCommand(Guid.NewGuid()));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyId_FailsOnId()
    {
        var result = _sut.Validate(new RestoreUserCommand(Guid.Empty));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(RestoreUserCommand.Id));
    }
}
