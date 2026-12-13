using Application.Notification.Features.Commands.MarkNotificationRead;

namespace Tests.Application.Notification.Features.Commands.MarkNotificationRead;

public class MarkNotificationReadValidatorTests
{
    private readonly MarkNotificationReadValidator _sut = new();

    [Fact]
    public void Validate_WithNotificationId_IsValid()
    {
        var result = _sut.Validate(new MarkNotificationReadCommand(Guid.NewGuid()));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyNotificationId_FailsOnNotificationId()
    {
        var result = _sut.Validate(new MarkNotificationReadCommand(Guid.Empty));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(MarkNotificationReadCommand.NotificationId));
    }
}
