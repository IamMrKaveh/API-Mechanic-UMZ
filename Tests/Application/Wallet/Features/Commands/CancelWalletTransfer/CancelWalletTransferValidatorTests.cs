using Application.Wallet.Features.Commands.CancelWalletTransfer;

namespace Tests.Application.Wallet.Features.Commands.CancelWalletTransfer;

public class CancelWalletTransferValidatorTests
{
    private readonly CancelWalletTransferValidator _sut = new();

    [Fact]
    public void Validate_WithTransferId_IsValid()
    {
        var result = _sut.Validate(new CancelWalletTransferCommand(Guid.NewGuid()));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyTransferId_FailsOnTransferId()
    {
        var result = _sut.Validate(new CancelWalletTransferCommand(Guid.Empty));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CancelWalletTransferCommand.TransferId));
    }
}
