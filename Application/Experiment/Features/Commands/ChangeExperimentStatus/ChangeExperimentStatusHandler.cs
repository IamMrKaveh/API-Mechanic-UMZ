using Application.Experiment.Features.Shared;
using Domain.Experiment.Interfaces;
using Domain.Experiment.ValueObjects;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Experiment.Features.Commands.ChangeExperimentStatus;

public sealed class ChangeExperimentStatusHandler(
    IExperimentRepository experimentRepository,
    IUnitOfWork unitOfWork,
    IFeatureManager featureManager,
    IDateTimeProvider dateTimeProvider)
    : ICommandHandler<ChangeExperimentStatusCommand, ExperimentDto>
{
    public async Task<ServiceResult<ExperimentDto>> Handle(
        ChangeExperimentStatusCommand request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.ABTesting))
            return ServiceResult<ExperimentDto>.Failure("قابلیت آزمایش A/B غیرفعال است.");

        var experiment = await experimentRepository.GetByIdAsync(ExperimentId.From(request.Id), ct);
        if (experiment is null)
            return ServiceResult<ExperimentDto>.NotFound("آزمایش یافت نشد.");

        var now = dateTimeProvider.UtcNow;

        try
        {
            switch (request.Action.ToLowerInvariant())
            {
                case "start":
                    experiment.Start(now);
                    break;
                case "pause":
                    experiment.Pause(now);
                    break;
                case "complete":
                    experiment.Complete(now);
                    break;
                default:
                    return ServiceResult<ExperimentDto>.Failure("عملیات نامعتبر است.");
            }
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
