using Application.Experiment.Features.Commands.CreateExperiment;
using Application.Experiment.Features.Shared;
using Domain.Experiment.Interfaces;
using Domain.Experiment.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Experiment.Features.Commands.UpdateExperiment;

public sealed class UpdateExperimentHandler(
    IExperimentRepository experimentRepository,
    IUnitOfWork unitOfWork,
    IFeatureManager featureManager,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<UpdateExperimentCommand, ExperimentDto>
{
    public async Task<ServiceResult<ExperimentDto>> Handle(
        UpdateExperimentCommand request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.ABTesting))
            return ServiceResult<ExperimentDto>.Failure("قابلیت آزمایش A/B غیرفعال است.");

        var experiment = await experimentRepository.GetByIdAsync(ExperimentId.From(request.Id), ct);
        if (experiment is null)
            return ServiceResult<ExperimentDto>.NotFound("آزمایش یافت نشد.");

        var variants = request.Variants
            .Select(v => ExperimentVariant.Create(v.Key, v.Weight))
            .ToList();

        try
        {
            experiment.UpdateDetails(
                request.Name,
                request.Description,
                variants,
                request.TrafficAllocation,
                request.PrimaryMetric,
                request.StartAt,
                request.EndAt,
                dateTimeProvider.UtcNow);
        }
        catch (DomainException ex)
        {
            return ServiceResult<ExperimentDto>.Failure(ex.Message, ErrorType.BusinessRule);
        }

        experimentRepository.Update(experiment);
        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<ExperimentDto>.Success(ExperimentMapper.ToDto(experiment));
    }
}
