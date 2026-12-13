using Application.Shipping.Features.Commands.SetDefaultShipping;

namespace Tests.Application.Shipping.Features.Commands.SetDefaultShipping;

public class SetDefaultShippingValidatorTests
{
    private readonly SetDefaultShippingValidator _sut = new();

    [Fact]
    public void Validate_WithId_IsValid()
    {
        var result = _sut.Validate(new SetDefaultShippingCommand(Guid.NewGuid()));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyId_FailsOnId()
    {
        var result = _sut.Validate(new SetDefaultShippingCommand(Guid.Empty));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(SetDefaultShippingCommand.Id));
    }
}
