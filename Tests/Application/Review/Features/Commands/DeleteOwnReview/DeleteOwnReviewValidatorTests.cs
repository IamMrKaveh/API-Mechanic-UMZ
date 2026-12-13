using Application.Review.Features.Commands.DeleteOwnReview;

namespace Tests.Application.Review.Features.Commands.DeleteOwnReview;

public class DeleteOwnReviewValidatorTests
{
    private readonly DeleteOwnReviewValidator _sut = new();

    [Fact]
    public void Validate_WithReviewId_IsValid()
    {
        var result = _sut.Validate(new DeleteOwnReviewCommand(Guid.NewGuid()));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyReviewId_FailsOnReviewId()
    {
        var result = _sut.Validate(new DeleteOwnReviewCommand(Guid.Empty));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(DeleteOwnReviewCommand.ReviewId));
    }
}
