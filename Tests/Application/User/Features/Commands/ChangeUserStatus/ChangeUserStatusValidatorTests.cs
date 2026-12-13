using Application.User.Features.Commands.ChangeUserStatus;

namespace Tests.Application.User.Features.Commands.ChangeUserStatus;

public class ChangeUserStatusValidatorTests
{
    private readonly ChangeUserStatusValidator _sut = new();

    [Fact]
    public void Validate_WithUserId_IsValid()
    {
        var result = _sut.Validate(new ChangeUserStatusCommand(Guid.NewGuid(), true));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyUserId_FailsOnUserId()
    {
        var result = _sut.Validate(new ChangeUserStatusCommand(Guid.Empty, false));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(ChangeUserStatusCommand.UserId));
    }
}
