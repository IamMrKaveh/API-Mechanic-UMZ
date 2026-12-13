using Application.Notification.Features.Commands.UpdateNotificationPreferences;
using Domain.Notification.ValueObjects;

namespace Tests.Application.Notification.Features.Commands.UpdateNotificationPreferences;

public class UpdateNotificationPreferencesValidatorTests
{
    private readonly UpdateNotificationPreferencesValidator _sut = new();

    [Fact]
    public void Validate_WithKnownTypeNames_IsValid()
    {
        var knownTypes = NotificationType.GetAll().Take(2).Select(t => t.Value).ToList();

        var result = _sut.Validate(new UpdateNotificationPreferencesCommand(knownTypes));

        result.IsValid.ShouldBeTrue();
        result.Errors.Count.ShouldBe(0);
    }

    [Fact]
    public void Validate_WithEmptyDisabledList_IsValid()
    {
        var result = _sut.Validate(new UpdateNotificationPreferencesCommand([]));

        result.IsValid.ShouldBeTrue();
    }

    [Fact]
    public void Validate_WithUnknownTypeName_FailsOnDisabledTypeNames()
    {
        var result = _sut.Validate(new UpdateNotificationPreferencesCommand(["NoSuchType123"]));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName.Contains(nameof(UpdateNotificationPreferencesCommand.DisabledTypeNames)));
    }

    [Fact]
    public void Validate_WithNullDisabledTypeNames_FailsOnDisabledTypeNames()
    {
        var result = _sut.Validate(new UpdateNotificationPreferencesCommand(null!));

        result.IsValid.ShouldBeFalse();
        result.Errors.ShouldContain(e => e.PropertyName.Contains(nameof(UpdateNotificationPreferencesCommand.DisabledTypeNames)));
    }
}
