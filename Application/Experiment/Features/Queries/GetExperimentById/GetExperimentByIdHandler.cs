using Application.Experiment.Features.Commands;
using Application.Experiment.Features.Shared;
using Domain.Experiment.Interfaces;
using Domain.Experiment.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;

namespace Application.Experiment.Features.Queries.GetExperimentById;

public sealed record GetExperimentByIdQuery(Guid Id) : IQuery<ExperimentDto>;

public sealed class GetExperimentByIdHandler(
    IExperimentRepository experimentRepository,
    IFeatureManager featureManager)
    : IQueryHandler<GetExperimentByIdQuery, ExperimentDto>
{
    public async Task<ServiceResult<ExperimentDto>> Handle(
        GetExperimentByIdQuery request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.ABTesting))
            return ServiceResult<ExperimentDto>.Failure("قابلیت آزمایش A/B غیرفعال است.");

        var experiment = await experimentRepository.GetByIdAsync(ExperimentId.From(request.Id), ct);
        if (experiment is null)
            return ServiceResult<ExperimentDto>.NotFound("آزمایش یافت نشد.");

        return ServiceResult<ExperimentDto>.Success(ExperimentMapper.ToDto(experiment));
    }
}
