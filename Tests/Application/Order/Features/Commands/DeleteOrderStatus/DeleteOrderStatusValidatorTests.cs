using Application.Order.Features.Commands.DeleteOrderStatus;

namespace Tests.Application.Order.Features.Commands.DeleteOrderStatus;

public class DeleteOrderStatusValidatorTests
{
    private readonly DeleteOrderStatusValidator _sut = new();

    [Fact]
    public void Validate_WithId_IsValid()
    {
        var result = _sut.Validate(new DeleteOrderStatusCommand(Guid.NewGuid()));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyId_FailsOnId()
    {
        var result = _sut.Validate(new DeleteOrderStatusCommand(Guid.Empty));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(DeleteOrderStatusCommand.Id));
    }
}
