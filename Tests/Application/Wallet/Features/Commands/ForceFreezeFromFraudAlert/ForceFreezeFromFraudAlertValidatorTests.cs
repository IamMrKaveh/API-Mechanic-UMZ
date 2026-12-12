using Application.Wallet.Features.Commands.ForceFreezeFromFraudAlert;

namespace Tests.Application.Wallet.Features.Commands.ForceFreezeFromFraudAlert;

public class ForceFreezeFromFraudAlertValidatorTests
{
    private readonly ForceFreezeFromFraudAlertValidator _sut = new();

    [Fact]
    public void Validate_WithAlertId_IsValid()
    {
        var result = _sut.Validate(new ForceFreezeFromFraudAlertCommand(Guid.NewGuid(), null));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyAlertId_FailsOnAlertId()
    {
        var result = _sut.Validate(new ForceFreezeFromFraudAlertCommand(Guid.Empty, "note"));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(ForceFreezeFromFraudAlertCommand.AlertId));
    }

    [Fact]
    public void Validate_WithAdditionalNoteExactly500Chars_IsValid()
    {
        var result = _sut.Validate(new ForceFreezeFromFraudAlertCommand(Guid.NewGuid(), new string('n', 500)));

        result.IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Validate_WithAdditionalNoteLongerThan500Chars_FailsOnAdditionalNote()
    {
        var result = _sut.Validate(new ForceFreezeFromFraudAlertCommand(Guid.NewGuid(), new string('n', 501)));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(ForceFreezeFromFraudAlertCommand.AdditionalNote));
    }
}
