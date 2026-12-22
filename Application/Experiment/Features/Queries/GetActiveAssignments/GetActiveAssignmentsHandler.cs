using Application.Common.Interfaces;
using Application.Experiment.Contracts;
using Application.Experiment.Features.Shared;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Experiment.Features.Queries.GetActiveAssignments;

public sealed record GetActiveAssignmentsQuery(bool RecordExposure) : IQuery<IReadOnlyList<ExperimentAssignmentDto>>;

public sealed class GetActiveAssignmentsHandler(
    IExperimentAssignmentService assignmentService,
    ICurrentUserService currentUserService,
    IFeatureManager featureManager)
    : IQueryHandler<GetActiveAssignmentsQuery, IReadOnlyList<ExperimentAssignmentDto>>
{
    public async Task<ServiceResult<IReadOnlyList<ExperimentAssignmentDto>>> Handle(
        GetActiveAssignmentsQuery request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.ABTesting))
            return ServiceResult<IReadOnlyList<ExperimentAssignmentDto>>.Success([]);

        var subject = new ExperimentSubject(currentUserService.UserId, currentUserService.GuestToken);
        var assignments = await assignmentService.ResolveAsync(subject, request.RecordExposure, ct);

        return ServiceResult<IReadOnlyList<ExperimentAssignmentDto>>.Success(
            assignments
                .Select(a => new ExperimentAssignmentDto
                {
                    ExperimentKey = a.ExperimentKey,
                    VariantKey = a.VariantKey
                })
                .ToList());
    }
}
