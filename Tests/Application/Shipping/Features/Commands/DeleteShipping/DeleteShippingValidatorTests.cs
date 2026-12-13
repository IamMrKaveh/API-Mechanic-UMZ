using Application.Shipping.Features.Commands.DeleteShipping;

namespace Tests.Application.Shipping.Features.Commands.DeleteShipping;

public class DeleteShippingValidatorTests
{
    private readonly DeleteShippingValidator _sut = new();

    [Fact]
    public void Validate_WithId_IsValid()
    {
        var result = _sut.Validate(new DeleteShippingCommand(Guid.NewGuid()));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyId_FailsOnId()
    {
        var result = _sut.Validate(new DeleteShippingCommand(Guid.Empty));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(DeleteShippingCommand.Id));
    }
}
