using Application.Auth.Features.Commands.LogoutAll;

namespace Tests.Application.Auth.Features.Commands.LogoutAll;

public class LogoutAllValidatorTests
{
    private readonly LogoutAllValidator _sut = new();

    [Fact]
    public void Validate_WithNullTargetUserId_IsValid()
    {
        var result = _sut.Validate(new LogoutAllCommand());

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithNonEmptyTargetUserId_IsValid()
    {
        var result = _sut.Validate(new LogoutAllCommand(Guid.NewGuid()));

        result.IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Validate_WithEmptyGuidTargetUserId_FailsOnTargetUserId()
    {
        var result = _sut.Validate(new LogoutAllCommand(Guid.Empty));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(LogoutAllCommand.TargetUserId));
    }
}
