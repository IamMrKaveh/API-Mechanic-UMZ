using Application.Wallet.Features.Commands.CompleteWalletTopUp;

namespace Tests.Application.Wallet.Features.Commands.CompleteWalletTopUp;

public class CompleteWalletTopUpValidatorTests
{
    private readonly CompleteWalletTopUpValidator _sut = new();

    [Fact]
    public void Validate_WithAuthorityAndStatus_IsValid()
    {
        var result = _sut.Validate(new CompleteWalletTopUpCommand("AUTH-123", "OK"));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Validate_WithEmptyAuthority_FailsOnAuthority(string? authority)
    {
        var result = _sut.Validate(new CompleteWalletTopUpCommand(authority!, "OK"));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CompleteWalletTopUpCommand.Authority));
    }

    [Fact]
    public void Validate_WithAuthorityLongerThan100Chars_FailsOnAuthority()
    {
        var result = _sut.Validate(new CompleteWalletTopUpCommand(new string('a', 101), "OK"));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CompleteWalletTopUpCommand.Authority));
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void Validate_WithEmptyStatus_FailsOnStatus(string? status)
    {
        var result = _sut.Validate(new CompleteWalletTopUpCommand("AUTH-123", status!));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CompleteWalletTopUpCommand.Status));
    }

    [Fact]
    public void Validate_WithStatusLongerThan50Chars_FailsOnStatus()
    {
        var result = _sut.Validate(new CompleteWalletTopUpCommand("AUTH-123", new string('s', 51)));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CompleteWalletTopUpCommand.Status));
    }
}
