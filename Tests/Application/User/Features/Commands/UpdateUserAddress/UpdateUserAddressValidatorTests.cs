using Application.User.Features.Commands.UpdateUserAddress;

namespace Tests.Application.User.Features.Commands.UpdateUserAddress;

public class UpdateUserAddressValidatorTests
{
    private readonly UpdateUserAddressValidator _sut = new();

    private static UpdateUserAddressCommand Valid() =>
        new(Guid.NewGuid(), "Home", "Ali Rezaei", "09123456789", "Tehran", "Tehran", "Valiasr St 1", "1234567890", true, 35.7m, 51.4m);

    [Fact]
    public void Validate_WithValidData_IsValid()
    {
        var result = _sut.Validate(Valid());

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyAddressId_FailsOnAddressId()
    {
        var result = _sut.Validate(Valid() with { AddressId = Guid.Empty });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(UpdateUserAddressCommand.AddressId));
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void Validate_WithEmptyReceiverName_FailsOnReceiverName(string? receiverName)
    {
        var result = _sut.Validate(Valid() with { ReceiverName = receiverName! });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(UpdateUserAddressCommand.ReceiverName));
    }

    [Fact]
    public void Validate_WithPostalCodeNotLength10_FailsOnPostalCode()
    {
        var result = _sut.Validate(Valid() with { PostalCode = "12345" });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(UpdateUserAddressCommand.PostalCode));
    }

    [Fact]
    public void Validate_WithLatitudeOutOfRange_FailsOnLatitude()
    {
        var result = _sut.Validate(Valid() with { Latitude = 95m });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(UpdateUserAddressCommand.Latitude));
    }
}
