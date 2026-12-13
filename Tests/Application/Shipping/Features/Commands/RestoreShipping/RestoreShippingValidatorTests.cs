using Application.Shipping.Features.Commands.RestoreShipping;

namespace Tests.Application.Shipping.Features.Commands.RestoreShipping;

public class RestoreShippingValidatorTests
{
    private readonly RestoreShippingValidator _sut = new();

    [Fact]
    public void Validate_WithId_IsValid()
    {
        var result = _sut.Validate(new RestoreShippingCommand(Guid.NewGuid()));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyId_FailsOnId()
    {
        var result = _sut.Validate(new RestoreShippingCommand(Guid.Empty));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(RestoreShippingCommand.Id));
    }
}
