using Application.Wishlist.Features.Commands.RemoveFromWishlist;

namespace Tests.Application.Wishlist.Features.Commands.RemoveFromWishlist;

public class RemoveFromWishlistValidatorTests
{
    private readonly RemoveFromWishlistValidator _sut = new();

    [Fact]
    public void Validate_WithProductId_IsValid()
    {
        var result = _sut.Validate(new RemoveFromWishlistCommand(Guid.NewGuid()));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyProductId_FailsOnProductId()
    {
        var result = _sut.Validate(new RemoveFromWishlistCommand(Guid.Empty));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(RemoveFromWishlistCommand.ProductId));
    }
}
