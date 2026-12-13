using Application.Wishlist.Features.Commands.ToggleWishlist;

namespace Tests.Application.Wishlist.Features.Commands.ToggleWishlist;

public class ToggleWishlistValidatorTests
{
    private readonly ToggleWishlistValidator _sut = new();

    [Fact]
    public void Validate_WithProductId_IsValid()
    {
        var result = _sut.Validate(new ToggleWishlistCommand(Guid.NewGuid()));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyProductId_FailsOnProductId()
    {
        var result = _sut.Validate(new ToggleWishlistCommand(Guid.Empty));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(ToggleWishlistCommand.ProductId));
    }
}
