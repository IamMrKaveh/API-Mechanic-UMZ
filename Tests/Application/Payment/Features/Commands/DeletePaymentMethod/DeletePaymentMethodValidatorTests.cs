using Application.Payment.Features.Commands.DeletePaymentMethod;

namespace Tests.Application.Payment.Features.Commands.DeletePaymentMethod;

public class DeletePaymentMethodValidatorTests
{
    private readonly DeletePaymentMethodValidator _sut = new();

    [Fact]
    public void Validate_WithId_IsValid()
    {
        var result = _sut.Validate(new DeletePaymentMethodCommand(Guid.NewGuid()));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyId_FailsOnId()
    {
        var result = _sut.Validate(new DeletePaymentMethodCommand(Guid.Empty));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(DeletePaymentMethodCommand.Id));
    }
}
