using Application.Wallet.Features.Commands.ApproveWithdrawal;

namespace Tests.Application.Wallet.Features.Commands.ApproveWithdrawal;

public class ApproveWithdrawalValidatorTests
{
    private readonly ApproveWithdrawalValidator _sut = new();

    [Fact]
    public void Validate_WithWithdrawalId_IsValid()
    {
        var result = _sut.Validate(new ApproveWithdrawalCommand(Guid.NewGuid()));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyWithdrawalId_FailsOnWithdrawalId()
    {
        var result = _sut.Validate(new ApproveWithdrawalCommand(Guid.Empty));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(ApproveWithdrawalCommand.WithdrawalId));
    }
}
