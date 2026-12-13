using Application.Brand.Features.Commands.DeleteBrand;

namespace Tests.Application.Brand.Features.Commands.DeleteBrand;

public class DeleteBrandValidatorTests
{
    private readonly DeleteBrandValidator _sut = new();

    [Fact]
    public void Validate_WithBrandId_IsValid()
    {
        var result = _sut.Validate(new DeleteBrandCommand(Guid.NewGuid()));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyBrandId_FailsOnBrandId()
    {
        var result = _sut.Validate(new DeleteBrandCommand(Guid.Empty));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(DeleteBrandCommand.BrandId));
    }
}
