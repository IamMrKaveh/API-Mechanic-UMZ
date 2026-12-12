using Application.Payment.Features.Commands.DeactivatePaymentMethod;

namespace Tests.Application.Payment.Features.Commands.DeactivatePaymentMethod;

public class DeactivatePaymentMethodValidatorTests
{
    private readonly DeactivatePaymentMethodValidator _sut = new();

    [Fact]
    public void Validate_WithId_IsValid()
    {
        var result = _sut.Validate(new DeactivatePaymentMethodCommand(Guid.NewGuid()));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyId_FailsOnId()
    {
        var result = _sut.Validate(new DeactivatePaymentMethodCommand(Guid.Empty));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(DeactivatePaymentMethodCommand.Id));
    }
}
