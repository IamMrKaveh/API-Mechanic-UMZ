using Application.Cart.Features.Commands.RemoveItemFromCart;

namespace Tests.Application.Cart.Features.Commands.RemoveItemFromCart;

public class RemoveItemFromCartValidatorTests
{
    private readonly RemoveItemFromCartValidator _sut = new();

    [Fact]
    public void Validate_WithVariantId_IsValid()
    {
        var result = _sut.Validate(new RemoveItemFromCartCommand(Guid.NewGuid()));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyVariantId_FailsOnVariantId()
    {
        var result = _sut.Validate(new RemoveItemFromCartCommand(Guid.Empty));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(RemoveItemFromCartCommand.VariantId));
    }
}
