using Domain.Notification.Aggregates;
using Domain.Notification.ValueObjects;
using Infrastructure.Persistence.Context;
using Microsoft.EntityFrameworkCore;
using Shouldly;
using Tests.TestInfrastructure.Builders;
using Tests.TestInfrastructure.Database;
using Xunit;
using NotificationPreferenceAggregate = Domain.Notification.Aggregates.NotificationPreference;

namespace Tests.Infrastructure.Notification.Configurations;

[Trait("Category", "Integration")]
[Collection(nameof(DatabaseCollection))]
public class NotificationPreferenceConfigurationTests(PostgresContainerFixture fixture) : IAsyncLifetime
{
    private readonly PostgresContainerFixture _fixture = fixture;
    private DBContext _context = null!;

    public Task InitializeAsync()
    {
        Skip.IfNot(_fixture.IsDockerAvailable, _fixture.UnavailabilityReason ?? "Docker engine not available.");

        _context = _fixture.CreateContext();
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        if (!_fixture.IsDockerAvailable)
            return;

        await _context.DisposeAsync();
        await _fixture.ResetAsync();
    }

    [SkippableFact]
    public void Model_DisabledTypeNames_HasValueComparer()
    {
        // Regression: without a comparer EF logs a model-validation warning at
        // startup and cannot reliably detect collection changes.
        var entityType = _context.Model.FindEntityType(typeof(NotificationPreferenceAggregate));
        entityType.ShouldNotBeNull();

        var property = entityType!.FindProperty(nameof(NotificationPreferenceAggregate.DisabledTypeNames));
        property.ShouldNotBeNull();
        property!.GetValueComparer().ShouldNotBeNull();
    }

    [SkippableFact]
    public async Task SaveChanges_PersistsDisabledTypeNamesAndRoundTrips()
    {
        var user = new UserBuilder().Build();
        user.ClearDomainEvents();
        await _context.Users.AddAsync(user);
        await _context.SaveChangesAsync();

        var now = TestClock.UtcNow;
        var preference = NotificationPreferenceAggregate.Create(NotificationPreferenceId.NewId(), user.Id, now);
        preference.Disable(NotificationType.OrderCreated, now);
        preference.Disable(NotificationType.PriceDropAlert, now);
        preference.ClearDomainEvents();
        await _context.NotificationPreferences.AddAsync(preference);
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();

        var reloaded = await _context.NotificationPreferences
            .FirstAsync(p => p.UserId == user.Id);

        reloaded.DisabledTypeNames.ShouldContain("OrderCreated");
        reloaded.DisabledTypeNames.ShouldContain("PriceDropAlert");
        reloaded.IsEnabled(NotificationType.OrderCreated).ShouldBeFalse();
        reloaded.IsEnabled(NotificationType.OrderPaid).ShouldBeTrue();
    }
}
