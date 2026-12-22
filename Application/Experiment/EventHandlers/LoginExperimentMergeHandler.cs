using Application.Common.Interfaces;
using Application.Experiment.Contracts;
using Domain.Security.Events;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Experiment.EventHandlers;

public sealed class LoginExperimentMergeHandler(
    IExperimentAssignmentService assignmentService,
    ICurrentUserService currentUserService,
    IFeatureManager featureManager)
    : INotificationHandler<DomainEventNotification<UserLoggedInEvent>>
{
    public async Task Handle(
        DomainEventNotification<UserLoggedInEvent> notification,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.ABTesting))
            return;

        var guestToken = currentUserService.GuestToken;
        if (string.IsNullOrWhiteSpace(guestToken))
            return;

        await assignmentService.MergeGuestAssignmentsAsync(
            notification.DomainEvent.UserId.Value,
            guestToken,
            ct);
    }
}
