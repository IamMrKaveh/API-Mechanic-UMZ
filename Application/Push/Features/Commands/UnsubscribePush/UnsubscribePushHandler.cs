using Domain.Notification.Interfaces;
using Domain.User.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Push.Features.Commands.UnsubscribePush;

public sealed class UnsubscribePushHandler(
    IPushSubscriptionRepository repository,
    IUnitOfWork unitOfWork,
    ICurrentUserService currentUserService,
    IFeatureManager featureManager)
    : ICommandHandler<UnsubscribePushCommand, Unit>
{
    public async Task<ServiceResult<Unit>> Handle(UnsubscribePushCommand request, CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.WebPush))
            return ServiceResult<Unit>.Success(Unit.Value);

        if (!currentUserService.UserId.HasValue)
            return ServiceResult<Unit>.Unauthorized("کاربر احراز هویت نشده است.");

        var userId = UserId.From(currentUserService.UserId.Value);
        var existing = await repository.GetByEndpointAsync(request.Endpoint, ct);
        if (existing is not null && existing.UserId == userId)
        {
            repository.Remove(existing);
            await unitOfWork.SaveChangesAsync(ct);
        }

        return ServiceResult<Unit>.Success(Unit.Value);
    }
}
