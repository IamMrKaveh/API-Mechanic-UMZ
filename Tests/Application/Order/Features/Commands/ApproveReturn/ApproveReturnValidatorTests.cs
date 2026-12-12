using Application.Order.Features.Commands.ApproveReturn;

namespace Tests.Application.Order.Features.Commands.ApproveReturn;

public class ApproveReturnValidatorTests
{
    private readonly ApproveReturnValidator _sut = new();

    [Fact]
    public void Validate_WithOrderIdAndReason_IsValid()
    {
        var result = _sut.Validate(new ApproveReturnCommand(Guid.NewGuid(), "damaged item"));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyOrderId_FailsOnOrderId()
    {
        var result = _sut.Validate(new ApproveReturnCommand(Guid.Empty, "damaged item"));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(ApproveReturnCommand.OrderId));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData(null)]
    public void Validate_WithEmptyReason_FailsOnReason(string? reason)
    {
        var result = _sut.Validate(new ApproveReturnCommand(Guid.NewGuid(), reason!));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(ApproveReturnCommand.Reason));
    }

    [Fact]
    public void Validate_WithReasonLongerThan500Chars_FailsOnReason()
    {
        var result = _sut.Validate(new ApproveReturnCommand(Guid.NewGuid(), new string('r', 501)));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(ApproveReturnCommand.Reason));
    }
}
