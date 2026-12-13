using Application.Inventory.Features.Commands.ReverseInventoryTransaction;

namespace Tests.Application.Inventory.Features.Commands.ReverseInventoryTransaction;

public class ReverseInventoryValidatorTests
{
    private readonly ReverseInventoryValidator _sut = new();

    private static ReverseInventoryCommand Valid() =>
        new(Guid.NewGuid(), "idem-1", "wrong entry");

    [Fact]
    public void Validate_WithValidData_IsValid()
    {
        var result = _sut.Validate(Valid());

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyVariantId_FailsOnVariantId()
    {
        var result = _sut.Validate(Valid() with { VariantId = Guid.Empty });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(ReverseInventoryCommand.VariantId));
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void Validate_WithEmptyIdempotencyKey_FailsOnIdempotencyKey(string? key)
    {
        var result = _sut.Validate(Valid() with { IdempotencyKey = key! });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(ReverseInventoryCommand.IdempotencyKey));
    }

    [Fact]
    public void Validate_WithReasonLongerThan500Chars_FailsOnReason()
    {
        var result = _sut.Validate(Valid() with { Reason = new string('r', 501) });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(ReverseInventoryCommand.Reason));
    }
}
