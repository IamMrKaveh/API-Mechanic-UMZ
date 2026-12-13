using Application.User.Features.Commands.UpdateUser;

namespace Tests.Application.User.Features.Commands.UpdateUser;

public class UpdateUserValidatorTests
{
    private readonly UpdateUserValidator _sut = new();

    private static UpdateUserCommand Valid() =>
        new(Guid.NewGuid(), "Ali", "Rezaei");

    [Fact]
    public void Validate_WithValidData_IsValid()
    {
        var result = _sut.Validate(Valid());

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyId_FailsOnId()
    {
        var result = _sut.Validate(Valid() with { Id = Guid.Empty });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(UpdateUserCommand.Id));
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void Validate_WithEmptyFirstName_FailsOnFirstName(string? firstName)
    {
        var result = _sut.Validate(Valid() with { FirstName = firstName! });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(UpdateUserCommand.FirstName));
    }

    [Fact]
    public void Validate_WithLastNameLongerThan50Chars_FailsOnLastName()
    {
        var result = _sut.Validate(Valid() with { LastName = new string('b', 51) });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(UpdateUserCommand.LastName));
    }
}
