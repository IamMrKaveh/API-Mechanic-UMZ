using Application.User.Features.Commands.ChangeUserRole;

namespace Tests.Application.User.Features.Commands.ChangeUserRole;

public class ChangeUserRoleValidatorTests
{
    private readonly ChangeUserRoleValidator _sut = new();

    [Fact]
    public void Validate_WithUserId_IsValid()
    {
        var result = _sut.Validate(new ChangeUserRoleCommand(Guid.NewGuid(), true));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyUserId_FailsOnUserId()
    {
        var result = _sut.Validate(new ChangeUserRoleCommand(Guid.Empty, false));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(ChangeUserRoleCommand.UserId));
    }
}
