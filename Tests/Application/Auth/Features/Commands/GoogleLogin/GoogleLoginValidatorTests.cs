using Application.Auth.Features.Commands.GoogleLogin;

namespace Tests.Application.Auth.Features.Commands.GoogleLogin;

public class GoogleLoginValidatorTests
{
    private readonly GoogleLoginValidator _sut = new();

    private static GoogleLoginCommand Valid() =>
        new("user@example.com", "Ali", "Rezaei", "google-provider-key-1");

    [Fact]
    public void Validate_WithValidData_IsValid()
    {
        var result = _sut.Validate(Valid());

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Validate_WithEmptyEmail_FailsOnEmail(string? email)
    {
        var command = Valid() with { Email = email! };

        var result = _sut.Validate(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(GoogleLoginCommand.Email));
    }

    [Theory]
    [InlineData("not-an-email")]
    [InlineData("user@")]
    [InlineData("@example.com")]
    public void Validate_WithMalformedEmail_FailsOnEmail(string email)
    {
        var command = Valid() with { Email = email };

        var result = _sut.Validate(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(GoogleLoginCommand.Email));
    }

    [Fact]
    public void Validate_WithEmailLongerThan200Chars_FailsOnEmail()
    {
        var command = Valid() with { Email = new string('a', 189) + "@example.com" };

        var result = _sut.Validate(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(GoogleLoginCommand.Email));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Validate_WithEmptyFirstName_FailsOnFirstName(string firstName)
    {
        var command = Valid() with { FirstName = firstName };

        var result = _sut.Validate(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(GoogleLoginCommand.FirstName));
    }

    [Fact]
    public void Validate_WithFirstNameLongerThan50Chars_FailsOnFirstName()
    {
        var command = Valid() with { FirstName = new string('a', 51) };

        var result = _sut.Validate(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(GoogleLoginCommand.FirstName));
    }

    [Fact]
    public void Validate_WithLastNameLongerThan50Chars_FailsOnLastName()
    {
        var command = Valid() with { LastName = new string('b', 51) };

        var result = _sut.Validate(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(GoogleLoginCommand.LastName));
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void Validate_WithEmptyProviderKey_FailsOnProviderKey(string? providerKey)
    {
        var command = Valid() with { ProviderKey = providerKey! };

        var result = _sut.Validate(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(GoogleLoginCommand.ProviderKey));
    }

    [Fact]
    public void Validate_WithProviderKeyLongerThan200Chars_FailsOnProviderKey()
    {
        var command = Valid() with { ProviderKey = new string('k', 201) };

        var result = _sut.Validate(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(GoogleLoginCommand.ProviderKey));
    }
}
