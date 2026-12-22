using Application.Experiment.Features.Commands;
using Application.Experiment.Features.Shared;
using Domain.Experiment.Interfaces;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Experiment.Features.Queries.GetExperiments;

public sealed record GetExperimentsQuery : IQuery<IReadOnlyList<ExperimentDto>>;

public sealed class GetExperimentsHandler(
    IExperimentRepository experimentRepository,
    IFeatureManager featureManager)
    : IQueryHandler<GetExperimentsQuery, IReadOnlyList<ExperimentDto>>
{
    public async Task<ServiceResult<IReadOnlyList<ExperimentDto>>> Handle(
        GetExperimentsQuery request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.ABTesting))
            return ServiceResult<IReadOnlyList<ExperimentDto>>.Failure("قابلیت آزمایش A/B غیرفعال است.");

        var experiments = await experimentRepository.ListAsync(ct);

        return ServiceResult<IReadOnlyList<ExperimentDto>>.Success(
            experiments.Select(ExperimentMapper.ToDto).ToList());
    }
}
