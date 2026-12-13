using Application.Discount.Features.Commands.DeleteDiscount;

namespace Tests.Application.Discount.Features.Commands.DeleteDiscount;

public class DeleteDiscountValidatorTests
{
    private readonly DeleteDiscountValidator _sut = new();

    [Fact]
    public void Validate_WithId_IsValid()
    {
        var result = _sut.Validate(new DeleteDiscountCommand(Guid.NewGuid()));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyId_FailsOnId()
    {
        var result = _sut.Validate(new DeleteDiscountCommand(Guid.Empty));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(DeleteDiscountCommand.Id));
    }
}
