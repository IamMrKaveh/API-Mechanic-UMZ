using Application.Product.Features.Commands.RestoreProduct;

namespace Tests.Application.Product.Features.Commands.RestoreProduct;

public class RestoreProductValidatorTests
{
    private readonly RestoreProductValidator _sut = new();

    [Fact]
    public void Validate_WithProductId_IsValid()
    {
        var result = _sut.Validate(new RestoreProductCommand(Guid.NewGuid()));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyProductId_FailsOnProductId()
    {
        var result = _sut.Validate(new RestoreProductCommand(Guid.Empty));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(RestoreProductCommand.ProductId));
    }
}
