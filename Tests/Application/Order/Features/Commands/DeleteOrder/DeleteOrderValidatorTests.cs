using Application.Order.Features.Commands.DeleteOrder;

namespace Tests.Application.Order.Features.Commands.DeleteOrder;

public class DeleteOrderValidatorTests
{
    private readonly DeleteOrderValidator _sut = new();

    [Fact]
    public void Validate_WithOrderId_IsValid()
    {
        var result = _sut.Validate(new DeleteOrderCommand(Guid.NewGuid()));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyOrderId_FailsOnOrderId()
    {
        var result = _sut.Validate(new DeleteOrderCommand(Guid.Empty));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(DeleteOrderCommand.OrderId));
    }
}
