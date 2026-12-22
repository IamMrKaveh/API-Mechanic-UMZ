using Application.Experiment.Features.Shared;
using Domain.Experiment.Interfaces;
using Domain.Experiment.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;
using ExperimentEntity = Domain.Experiment.Aggregates.Experiment;

namespace Application.Experiment.Features.Commands.CreateExperiment;

public sealed class CreateExperimentHandler(
    IExperimentRepository experimentRepository,
    IUnitOfWork unitOfWork,
    IFeatureManager featureManager,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<CreateExperimentCommand, ExperimentDto>
{
    public async Task<ServiceResult<ExperimentDto>> Handle(
        CreateExperimentCommand request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.ABTesting))
            return ServiceResult<ExperimentDto>.Failure("قابلیت آزمایش A/B غیرفعال است.");

        ExperimentKey key;
        try
        {
            key = ExperimentKey.Create(request.Key);
        }
        catch (DomainException ex)
        {
            return ServiceResult<ExperimentDto>.Failure(ex.Message, ErrorType.BusinessRule);
        }

        var existing = await experimentRepository.GetByKeyAsync(key.Value, ct);
        if (existing is not null)
            return ServiceResult<ExperimentDto>.Conflict("آزمایشی با این کلید ثبت شده است.");

        var variants = request.Variants
            .Select(v => ExperimentVariant.Create(v.Key, v.Weight))
            .ToList();

        var now = dateTimeProvider.UtcNow;

        var experiment = ExperimentEntity.Create(
            key,
            request.Name,
            request.Description,
            variants,
            request.TrafficAllocation,
            request.PrimaryMetric,
            request.StartAt,
            request.EndAt,
            now);

        await experimentRepository.AddAsync(experiment, ct);
        await unitOfWork.SaveChangesAsync(ct);

        return ServiceResult<ExperimentDto>.Success(ExperimentMapper.ToDto(experiment));
    }
}
