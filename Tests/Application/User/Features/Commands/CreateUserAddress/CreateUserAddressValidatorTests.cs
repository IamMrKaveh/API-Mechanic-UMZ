using Application.User.Features.Commands.CreateUserAddress;

namespace Tests.Application.User.Features.Commands.CreateUserAddress;

public class CreateUserAddressValidatorTests
{
    private readonly CreateUserAddressValidator _sut = new();

    private static CreateUserAddressCommand Valid() =>
        new("Home", "Ali Rezaei", "09123456789", "Tehran", "Tehran", "Valiasr St 1", "1234567890", true, 35.7m, 51.4m);

    [Fact]
    public void Validate_WithValidData_IsValid()
    {
        var result = _sut.Validate(Valid());

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void Validate_WithEmptyTitle_FailsOnTitle(string? title)
    {
        var result = _sut.Validate(Valid() with { Title = title! });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateUserAddressCommand.Title));
    }

    [Theory]
    [InlineData("")]
    [InlineData("123")]
    public void Validate_WithInvalidPhoneNumber_FailsOnPhoneNumber(string phoneNumber)
    {
        var result = _sut.Validate(Valid() with { PhoneNumber = phoneNumber });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateUserAddressCommand.PhoneNumber));
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void Validate_WithEmptyProvince_FailsOnProvince(string? province)
    {
        var result = _sut.Validate(Valid() with { Province = province! });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateUserAddressCommand.Province));
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void Validate_WithEmptyCity_FailsOnCity(string? city)
    {
        var result = _sut.Validate(Valid() with { City = city! });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateUserAddressCommand.City));
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void Validate_WithEmptyAddress_FailsOnAddress(string? address)
    {
        var result = _sut.Validate(Valid() with { Address = address! });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateUserAddressCommand.Address));
    }

    [Theory]
    [InlineData("")]
    [InlineData("12345")]
    [InlineData("12345678901")]
    public void Validate_WithPostalCodeNotLength10_FailsOnPostalCode(string postalCode)
    {
        var result = _sut.Validate(Valid() with { PostalCode = postalCode });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateUserAddressCommand.PostalCode));
    }

    [Theory]
    [InlineData(91)]
    [InlineData(-91)]
    public void Validate_WithLatitudeOutOfRange_FailsOnLatitude(decimal latitude)
    {
        var result = _sut.Validate(Valid() with { Latitude = latitude });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateUserAddressCommand.Latitude));
    }

    [Theory]
    [InlineData(181)]
    [InlineData(-181)]
    public void Validate_WithLongitudeOutOfRange_FailsOnLongitude(decimal longitude)
    {
        var result = _sut.Validate(Valid() with { Longitude = longitude });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(CreateUserAddressCommand.Longitude));
    }

    [Fact]
    public void Validate_WithNullCoordinates_IsValid()
    {
        var result = _sut.Validate(Valid() with { Latitude = null, Longitude = null });

        result.IsValid.ShouldBeTrue();
    }
}
