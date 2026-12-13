using Application.Category.Features.Commands.DeleteCategory;

namespace Tests.Application.Category.Features.Commands.DeleteCategory;

public class DeleteCategoryValidatorTests
{
    private readonly DeleteCategoryValidator _sut = new();

    [Fact]
    public void Validate_WithCategoryId_IsValid()
    {
        var result = _sut.Validate(new DeleteCategoryCommand(Guid.NewGuid()));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyCategoryId_FailsOnCategoryId()
    {
        var result = _sut.Validate(new DeleteCategoryCommand(Guid.Empty));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(DeleteCategoryCommand.CategoryId));
    }
}
