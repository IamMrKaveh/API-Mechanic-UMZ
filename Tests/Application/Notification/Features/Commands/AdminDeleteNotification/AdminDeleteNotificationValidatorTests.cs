using Application.Notification.Features.Commands.AdminDeleteNotification;

namespace Tests.Application.Notification.Features.Commands.AdminDeleteNotification;

public class AdminDeleteNotificationValidatorTests
{
    private readonly AdminDeleteNotificationValidator _sut = new();

    [Fact]
    public void Validate_WithNotificationId_IsValid()
    {
        var result = _sut.Validate(new AdminDeleteNotificationCommand(Guid.NewGuid()));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyNotificationId_FailsOnNotificationId()
    {
        var result = _sut.Validate(new AdminDeleteNotificationCommand(Guid.Empty));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(AdminDeleteNotificationCommand.NotificationId));
    }
}
