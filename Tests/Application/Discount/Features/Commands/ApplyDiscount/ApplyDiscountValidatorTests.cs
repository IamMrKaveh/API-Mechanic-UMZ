using Application.Discount.Features.Commands.ApplyDiscount;

namespace Tests.Application.Discount.Features.Commands.ApplyDiscount;

public class ApplyDiscountValidatorTests
{
    private readonly ApplyDiscountValidator _sut = new();

    private static ApplyDiscountCommand Valid() =>
        new("SAVE10", 500_000m, Guid.NewGuid());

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
    public void Validate_WithEmptyCode_FailsOnCode(string? code)
    {
        var result = _sut.Validate(Valid() with { Code = code! });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(ApplyDiscountCommand.Code));
    }

    [Fact]
    public void Validate_WithCodeLongerThan50Chars_FailsOnCode()
    {
        var result = _sut.Validate(Valid() with { Code = new string('c', 51) });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(ApplyDiscountCommand.Code));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-100)]
    public void Validate_WithNonPositiveOrderAmount_FailsOnOrderAmount(decimal amount)
    {
        var result = _sut.Validate(Valid() with { OrderAmount = amount });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(ApplyDiscountCommand.OrderAmount));
    }

    [Fact]
    public void Validate_WithEmptyOrderId_FailsOnOrderId()
    {
        var result = _sut.Validate(Valid() with { OrderId = Guid.Empty });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(ApplyDiscountCommand.OrderId));
    }
}
