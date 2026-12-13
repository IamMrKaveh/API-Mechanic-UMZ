using Application.Notification.Features.Commands.AdminSendNotification;

namespace Tests.Application.Notification.Features.Commands.AdminSendNotification;

public class AdminSendNotificationValidatorTests
{
    private readonly AdminSendNotificationValidator _sut = new();

    private static AdminSendNotificationCommand Valid() =>
        new("Title", "Message body", "OrderPlaced", null, false, Guid.NewGuid());

    [Fact]
    public void Validate_WithValidData_IsValid()
    {
        var result = _sut.Validate(Valid());

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithSendToAllAndNoUserId_IsValid()
    {
        var result = _sut.Validate(Valid() with { SendToAll = true, UserId = null });

        result.IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Validate_WithNeitherSendToAllNorUserId_Fails()
    {
        var result = _sut.Validate(Valid() with { SendToAll = false, UserId = null });

        result.IsValid.ShouldBeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void Validate_WithEmptyTitle_FailsOnTitle(string? title)
    {
        var result = _sut.Validate(Valid() with { Title = title! });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(AdminSendNotificationCommand.Title));
    }

    [Fact]
    public void Validate_WithTitleLongerThan200Chars_FailsOnTitle()
    {
        var result = _sut.Validate(Valid() with { Title = new string('t', 201) });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(AdminSendNotificationCommand.Title));
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void Validate_WithEmptyMessage_FailsOnMessage(string? message)
    {
        var result = _sut.Validate(Valid() with { Message = message! });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(AdminSendNotificationCommand.Message));
    }

    [Fact]
    public void Validate_WithMessageLongerThan1000Chars_FailsOnMessage()
    {
        var result = _sut.Validate(Valid() with { Message = new string('m', 1001) });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(AdminSendNotificationCommand.Message));
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    public void Validate_WithEmptyType_FailsOnType(string? type)
    {
        var result = _sut.Validate(Valid() with { Type = type! });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(AdminSendNotificationCommand.Type));
    }

    [Fact]
    public void Validate_WithActionUrlLongerThan500Chars_FailsOnActionUrl()
    {
        var result = _sut.Validate(Valid() with { ActionUrl = new string('u', 501) });

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName == nameof(AdminSendNotificationCommand.ActionUrl));
    }
}
