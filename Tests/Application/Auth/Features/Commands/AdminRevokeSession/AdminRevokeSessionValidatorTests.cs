using Application.Auth.Features.Commands.AdminRevokeSession;

namespace Tests.Application.Auth.Features.Commands.AdminRevokeSession;

public class AdminRevokeSessionValidatorTests
{
    private readonly AdminRevokeSessionValidator _sut = new();

    [Fact]
    public void Validate_WithBothIds_IsValid()
    {
        var command = new AdminRevokeSessionCommand(Guid.NewGuid(), Guid.NewGuid());

        var result = _sut.Validate(command);

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void Validate_WithEmptyRequiredId_FailsOnThatProperty(bool targetEmpty, bool sessionEmpty)
    {
        var command = new AdminRevokeSessionCommand(
            targetEmpty ? Guid.Empty : Guid.NewGuid(),
            sessionEmpty ? Guid.Empty : Guid.NewGuid());

        var result = _sut.Validate(command);

        result.IsValid.ShouldBeFalse();
        if (targetEmpty)
            result.Errors.ShouldContain(e => e.PropertyName == nameof(AdminRevokeSessionCommand.TargetUserId));
        if (sessionEmpty)
            result.Errors.ShouldContain(e => e.PropertyName == nameof(AdminRevokeSessionCommand.SessionId));
    }
}
