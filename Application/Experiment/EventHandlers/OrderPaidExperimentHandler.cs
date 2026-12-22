using Application.Experiment.Services;
using Domain.Experiment.Entities;
using Domain.Experiment.Enums;
using Domain.Experiment.Interfaces;
using Domain.Experiment.Services;
using Domain.Order.Events;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Experiment.EventHandlers;

public sealed class OrderPaidExperimentHandler(
    IExperimentRepository experimentRepository,
    IFeatureManager featureManager,
    IDateTimeProvider dateTimeProvider)
    : INotificationHandler<DomainEventNotification<OrderPaidEvent>>
{
    public async Task Handle(DomainEventNotification<OrderPaidEvent> notification, CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.ABTesting))
            return;

        var evt = notification.DomainEvent;
        var subjectKey = ExperimentAssignmentCalculator.BuildSubjectKey(evt.UserId.Value, null);

        if (string.IsNullOrWhiteSpace(subjectKey))
            return;

        var assignments = await experimentRepository.ListAssignmentsAsync(subjectKey, ct);
        if (assignments.Count == 0)
            return;

        var experiments = await experimentRepository.ListAsync(ct);
        var byId = experiments.ToDictionary(e => e.Id.Value);
        var now = dateTimeProvider.UtcNow;

        foreach (var assignment in assignments)
        {
            if (!byId.TryGetValue(assignment.ExperimentId.Value, out var experiment))
                continue;

            if (experiment.Status == ExperimentStatus.Draft)
                continue;

            var conversion = ExperimentConversion.Create(
                experiment.Id,
                subjectKey,
                assignment.VariantKey,
                evt.OrderId.Value,
                evt.PaidAmount,
                now);

            await experimentRepository.TryAddConversionAsync(conversion, ct);
        }
    }
}
