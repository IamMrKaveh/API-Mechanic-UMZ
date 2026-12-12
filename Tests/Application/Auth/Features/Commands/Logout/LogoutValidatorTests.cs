using Application.Auth.Features.Commands.Logout;

namespace Tests.Application.Auth.Features.Commands.Logout;

public class LogoutValidatorTests
{
    private readonly LogoutValidator _sut = new();

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("short-token")]
    public void Validate_WithNullOrShortRefreshToken_IsValid(string? refreshToken)
    {
        var command = new LogoutCommand(refreshToken);

        var result = _sut.Validate(command);

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithRefreshTokenExactly512Chars_IsValid()
    {
        var command = new LogoutCommand(new string('t', 512));

        var result = _sut.Validate(command);

        result.IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Validate_WithRefreshTokenLongerThan512Chars_FailsOnRefreshToken()
    {
        var command = new LogoutCommand(new string('t', 513));

        var result = _sut.Validate(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(LogoutCommand.RefreshToken));
    }
}
