using Application.Discount.Features.Commands.CancelDiscountUsage;

namespace Tests.Application.Discount.Features.Commands.CancelDiscountUsage;

public class CancelDiscountUsageValidatorTests
{
    private readonly CancelDiscountUsageValidator _sut = new();

    [Fact]
    public void Validate_WithBothIds_IsValid()
    {
        var result = _sut.Validate(new CancelDiscountUsageCommand(Guid.NewGuid(), Guid.NewGuid()));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public void Validate_WithEmptyRequiredId_FailsOnThatProperty(bool discountEmpty, bool orderEmpty)
    {
        var command = new CancelDiscountUsageCommand(
            discountEmpty ? Guid.Empty : Guid.NewGuid(),
            orderEmpty ? Guid.Empty : Guid.NewGuid());

        var result = _sut.Validate(command);

        result.IsValid.ShouldBeFalse();
        if (discountEmpty)
            result.Errors.ShouldContain(e => e.PropertyName == nameof(CancelDiscountUsageCommand.DiscountCodeId));
        if (orderEmpty)
            result.Errors.ShouldContain(e => e.PropertyName == nameof(CancelDiscountUsageCommand.OrderId));
    }
}
