using Application.Loyalty.Contracts;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Loyalty.Features.Commands.AdjustLoyaltyPoints;

public sealed record AdjustLoyaltyPointsCommand(
    Guid UserId,
    int Points,
    string Reason) : ICommand;

public sealed class AdjustLoyaltyPointsHandler(
    ILoyaltyService loyaltyService,
    IFeatureManager featureManager)
    : ICommandHandler<AdjustLoyaltyPointsCommand>
{
    public async Task<ServiceResult> Handle(AdjustLoyaltyPointsCommand request, CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.Loyalty))
            return ServiceResult.Failure("قابلیت باشگاه مشتریان غیرفعال است.");

        return await loyaltyService.AdjustAsync(request.UserId, request.Points, request.Reason, ct);
    }
}
