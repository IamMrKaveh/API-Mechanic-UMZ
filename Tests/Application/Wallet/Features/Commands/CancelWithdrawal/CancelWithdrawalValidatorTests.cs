using Application.Wallet.Features.Commands.CancelWithdrawal;

namespace Tests.Application.Wallet.Features.Commands.CancelWithdrawal;

public class CancelWithdrawalValidatorTests
{
    private readonly CancelWithdrawalValidator _sut = new();

    [Fact]
    public void Validate_WithWithdrawalId_IsValid()
    {
        var result = _sut.Validate(new CancelWithdrawalCommand(Guid.NewGuid()));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyWithdrawalId_FailsOnWithdrawalId()
    {
        var result = _sut.Validate(new CancelWithdrawalCommand(Guid.Empty));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CancelWithdrawalCommand.WithdrawalId));
    }
}
