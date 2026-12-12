using Application.Order.Features.Commands.DeleteOrderItem;

namespace Tests.Application.Order.Features.Commands.DeleteOrderItem;

public class DeleteOrderItemValidatorTests
{
    private readonly DeleteOrderItemValidator _sut = new();

    [Fact]
    public void Validate_WithId_IsValid()
    {
        var result = _sut.Validate(new DeleteOrderItemCommand(Guid.NewGuid()));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyId_FailsOnId()
    {
        var result = _sut.Validate(new DeleteOrderItemCommand(Guid.Empty));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(DeleteOrderItemCommand.Id));
    }
}
