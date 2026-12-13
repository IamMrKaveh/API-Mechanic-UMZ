using Application.User.Features.Commands.DeleteUserAddress;

namespace Tests.Application.User.Features.Commands.DeleteUserAddress;

public class DeleteUserAddressValidatorTests
{
    private readonly DeleteUserAddressValidator _sut = new();

    [Fact]
    public void Validate_WithAddressId_IsValid()
    {
        var result = _sut.Validate(new DeleteUserAddressCommand(Guid.NewGuid()));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyAddressId_FailsOnAddressId()
    {
        var result = _sut.Validate(new DeleteUserAddressCommand(Guid.Empty));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(DeleteUserAddressCommand.AddressId));
    }
}
