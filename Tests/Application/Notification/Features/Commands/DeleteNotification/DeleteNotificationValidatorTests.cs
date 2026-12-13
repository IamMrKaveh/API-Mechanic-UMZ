using Application.Notification.Features.Commands.DeleteNotification;

namespace Tests.Application.Notification.Features.Commands.DeleteNotification;

public class DeleteNotificationValidatorTests
{
    private readonly DeleteNotificationValidator _sut = new();

    [Fact]
    public void Validate_WithNotificationId_IsValid()
    {
        var result = _sut.Validate(new DeleteNotificationCommand(Guid.NewGuid()));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyNotificationId_FailsOnNotificationId()
    {
        var result = _sut.Validate(new DeleteNotificationCommand(Guid.Empty));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(DeleteNotificationCommand.NotificationId));
    }
}
