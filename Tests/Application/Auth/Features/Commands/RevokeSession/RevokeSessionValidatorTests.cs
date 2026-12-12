using Application.Auth.Features.Commands.RevokeSession;

namespace Tests.Application.Auth.Features.Commands.RevokeSession;

public class RevokeSessionValidatorTests
{
    private readonly RevokeSessionValidator _sut = new();

    [Fact]
    public void Validate_WithSessionId_IsValid()
    {
        var result = _sut.Validate(new RevokeSessionCommand(Guid.NewGuid()));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptySessionId_FailsOnSessionId()
    {
        var result = _sut.Validate(new RevokeSessionCommand(Guid.Empty));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(RevokeSessionCommand.SessionId));
    }
}
