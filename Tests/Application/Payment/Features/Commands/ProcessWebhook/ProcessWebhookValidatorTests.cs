using Application.Payment.Features.Commands.ProcessWebhook;

namespace Tests.Application.Payment.Features.Commands.ProcessWebhook;

public class ProcessWebhookValidatorTests
{
    private readonly ProcessWebhookValidator _sut = new();

    [Fact]
    public void Validate_WithAuthorityAndStatus_IsValid()
    {
        var result = _sut.Validate(new ProcessWebhookCommand("AUTH-1", "OK"));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void Validate_WithEmptyAuthority_FailsOnAuthority(string? authority)
    {
        var result = _sut.Validate(new ProcessWebhookCommand(authority!, "OK"));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(ProcessWebhookCommand.Authority));
    }

    [Fact]
    public void Validate_WithAuthorityLongerThan100Chars_FailsOnAuthority()
    {
        var result = _sut.Validate(new ProcessWebhookCommand(new string('a', 101), "OK"));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(ProcessWebhookCommand.Authority));
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void Validate_WithEmptyStatus_FailsOnStatus(string? status)
    {
        var result = _sut.Validate(new ProcessWebhookCommand("AUTH-1", status!));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(ProcessWebhookCommand.Status));
    }

    [Fact]
    public void Validate_WithStatusLongerThan50Chars_FailsOnStatus()
    {
        var result = _sut.Validate(new ProcessWebhookCommand("AUTH-1", new string('s', 51)));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(ProcessWebhookCommand.Status));
    }

    [Fact]
    public void Validate_WithNonceLongerThan200Chars_FailsOnNonce()
    {
        var result = _sut.Validate(new ProcessWebhookCommand("AUTH-1", "OK", new string('n', 201)));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(ProcessWebhookCommand.Nonce));
    }

    [Fact]
    public void Validate_WithNullNonce_IsValid()
    {
        var result = _sut.Validate(new ProcessWebhookCommand("AUTH-1", "OK", null));

        result.IsValid.ShouldBeTrue();
    }
}
