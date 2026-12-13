using Application.User.Features.Commands.CreateUser;

namespace Tests.Application.User.Features.Commands.CreateUser;

public class CreateUserValidatorTests
{
    private readonly CreateUserValidator _sut = new();

    private static CreateUserCommand Valid() =>
        new("09123456789", "Ali", "Rezaei", "ali@example.com");

    [Fact]
    public void Validate_WithValidData_IsValid()
    {
        var result = _sut.Validate(Valid());

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Theory]
    [InlineData("")]
    [InlineData("123")]
    [InlineData("08123456789")]
    [InlineData(null)]
    public void Validate_WithInvalidPhoneNumber_FailsOnPhoneNumber(string? phoneNumber)
    {
        var result = _sut.Validate(Valid() with { PhoneNumber = phoneNumber! });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateUserCommand.PhoneNumber));
    }

    [Fact]
    public void Validate_WithFirstNameLongerThan50Chars_FailsOnFirstName()
    {
        var result = _sut.Validate(Valid() with { FirstName = new string('a', 51) });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateUserCommand.FirstName));
    }

    [Fact]
    public void Validate_WithLastNameLongerThan50Chars_FailsOnLastName()
    {
        var result = _sut.Validate(Valid() with { LastName = new string('b', 51) });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateUserCommand.LastName));
    }

    [Fact]
    public void Validate_WithMalformedEmail_FailsOnEmail()
    {
        var result = _sut.Validate(Valid() with { Email = "not-an-email" });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateUserCommand.Email));
    }

    [Fact]
    public void Validate_WithEmailLongerThan200Chars_FailsOnEmail()
    {
        var result = _sut.Validate(Valid() with { Email = new string('a', 191) + "@example.com" });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateUserCommand.Email));
    }
}
