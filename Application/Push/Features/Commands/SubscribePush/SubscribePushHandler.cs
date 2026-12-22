using Domain.Notification.Aggregates;
using Domain.Notification.Interfaces;
using Domain.User.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Push.Features.Commands.SubscribePush;

public sealed class SubscribePushHandler(
    IPushSubscriptionRepository repository,
    IUnitOfWork unitOfWork,
    ICurrentUserService currentUserService,
    IDateTimeProvider dateTimeProvider,
    IFeatureManager featureManager)
    : ICommandHandler<SubscribePushCommand, Unit>
{
    public async Task<ServiceResult<Unit>> Handle(SubscribePushCommand request, CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.WebPush))
            return ServiceResult<Unit>.Failure("اعلان مرورگر غیرفعال است.");

        if (!currentUserService.UserId.HasValue)
            return ServiceResult<Unit>.Unauthorized("کاربر احراز هویت نشده است.");

        var userId = UserId.From(currentUserService.UserId.Value);
        var now = dateTimeProvider.UtcNow;
        var existing = await repository.GetByEndpointAsync(request.Endpoint, ct);
        if (existing is not null)
        {
            if (existing.UserId != userId)
                existing.Reassign(userId);
            existing.RefreshKeys(request.P256dh, request.Auth);
            repository.Update(existing);
        }
        else
        {
            var subscription = PushSubscription.Create(
                userId, request.Endpoint, request.P256dh, request.Auth, now);
            await repository.AddAsync(subscription, ct);
        }

        await unitOfWork.SaveChangesAsync(ct);
        return ServiceResult<Unit>.Success(Unit.Value);
    }
}
