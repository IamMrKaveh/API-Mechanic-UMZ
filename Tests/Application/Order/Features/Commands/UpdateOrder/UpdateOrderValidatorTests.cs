using Application.Order.Features.Commands.UpdateOrder;
using Application.Order.Features.Shared;

namespace Tests.Application.Order.Features.Commands.UpdateOrder;

public class UpdateOrderValidatorTests
{
    private readonly UpdateOrderValidator _sut = new();

    [Fact]
    public void Validate_WithOrderIdAndDto_IsValid()
    {
        var command = new UpdateOrderCommand(Guid.NewGuid(), new UpdateOrderDto(), "rv-1");

        var result = _sut.Validate(command);

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyOrderId_FailsOnOrderId()
    {
        var command = new UpdateOrderCommand(Guid.Empty, new UpdateOrderDto(), null);

        var result = _sut.Validate(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(UpdateOrderCommand.OrderId));
    }

    [Fact]
    public void Validate_WithNullDto_FailsOnDto()
    {
        var command = new UpdateOrderCommand(Guid.NewGuid(), null!, null);

        var result = _sut.Validate(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(UpdateOrderCommand.Dto));
    }

    [Fact]
    public void Validate_WithRowVersionLongerThan64Chars_FailsOnRowVersion()
    {
        var command = new UpdateOrderCommand(Guid.NewGuid(), new UpdateOrderDto(), new string('v', 65));

        var result = _sut.Validate(command);

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(UpdateOrderCommand.RowVersion));
    }

    [Fact]
    public void Validate_WithNullRowVersion_IsValid()
    {
        var command = new UpdateOrderCommand(Guid.NewGuid(), new UpdateOrderDto(), null);

        var result = _sut.Validate(command);

        result.IsValid.ShouldBeTrue();
    }
}
