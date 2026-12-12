using Application.Payment.Features.Commands.ActivatePaymentMethod;

namespace Tests.Application.Payment.Features.Commands.ActivatePaymentMethod;

public class ActivatePaymentMethodValidatorTests
{
    private readonly ActivatePaymentMethodValidator _sut = new();

    [Fact]
    public void Validate_WithId_IsValid()
    {
        var result = _sut.Validate(new ActivatePaymentMethodCommand(Guid.NewGuid()));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyId_FailsOnId()
    {
        var result = _sut.Validate(new ActivatePaymentMethodCommand(Guid.Empty));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(ActivatePaymentMethodCommand.Id));
    }
}
