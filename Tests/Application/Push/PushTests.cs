using Application.Push.Contracts;
using Application.Push.Features.Commands.SubscribePush;
using Domain.Notification.Aggregates;
using Domain.Notification.Interfaces;
using Domain.Notification.ValueObjects;
using Domain.User.ValueObjects;
using Infrastructure.Notification.Services;
using Microsoft.Extensions.Options;
using SharedContracts.FeatureManagement;
using PushSubscriptionEntity = Domain.Notification.Aggregates.PushSubscription;

namespace Tests.Application.Push;

public class PushTests : HandlerTestBase
{
    private readonly IPushSubscriptionRepository _repo = Substitute.For<IPushSubscriptionRepository>();
    private readonly IFeatureManager _features = Substitute.For<IFeatureManager>();

    [Fact]
    public async Task Subscribe_SameEndpointTwice_IsIdempotentAndRefreshesKeys()
    {
        var userId = UserId.NewId();
        CurrentUserService.UserId.Returns(userId.Value);
        _features.IsEnabledAsync(FeatureFlags.WebPush).Returns(true);
        var existing = PushSubscriptionEntity.Create(userId, "https://push.example/1", "old", "old", TestClock.UtcNow);
        _repo.GetByEndpointAsync("https://push.example/1", Arg.Any<CancellationToken>()).Returns(existing);

        var handler = new SubscribePushHandler(_repo, UnitOfWork, CurrentUserService, DateTimeProvider, _features);
        var result = await handler.Handle(new SubscribePushCommand("https://push.example/1", "new-p256", "new-auth"), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        existing.P256dh.ShouldBe("new-p256");
        existing.Auth.ShouldBe("new-auth");
        _repo.Received(1).Update(existing);
        await _repo.DidNotReceive().AddAsync(Arg.Any<PushSubscriptionEntity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task NotificationService_WhenPushEndpointExpired_RemovesSubscription()
    {
        var userId = UserId.NewId();
        _features.IsEnabledAsync(FeatureFlags.WebPush).Returns(true);
        var subscription = PushSubscriptionEntity.Create(userId, "https://push.example/expired", "p", "a", TestClock.UtcNow);
        var notificationRepo = Substitute.For<INotificationRepository>();
        var prefRepo = Substitute.For<INotificationPreferenceRepository>();
        prefRepo.GetByUserIdAsync(userId, Arg.Any<CancellationToken>()).Returns((NotificationPreference?)null);
        _repo.ListByUserIdAsync(userId, Arg.Any<CancellationToken>()).Returns([subscription]);
        var sender = Substitute.For<IWebPushSender>();
        sender.SendAsync(subscription, Arg.Any<WebPushPayload>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(WebPushSendStatus.Expired));

        var service = new NotificationService(
            notificationRepo, prefRepo, AuditService, UnitOfWork, sender, _repo, _features);

        await service.CreateNotificationAsync(
            userId, "عنوان", "متن", NotificationType.StockAlert.Value, "/products", null, null, CancellationToken.None);

        _repo.Received(1).Remove(subscription);
    }
}
