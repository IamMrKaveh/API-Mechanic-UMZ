using Application.Audit.Contracts;
using Application.Common.Interfaces;
using Application.Risk.Contracts;
using Application.Risk.Features.Shared;
using Application.Risk.Options;
using Domain.Risk.Aggregates;
using Domain.Risk.Interfaces;
using Domain.Risk.ValueObjects;
using Microsoft.Extensions.Options;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;

namespace Application.Risk.Features.Commands.PromoteRiskModel;

public sealed record PromoteRiskModelCommand(Guid ModelId) : ICommand<RiskModelDto>;

public sealed class PromoteRiskModelHandler(
    IRiskRepository repository,
    IUnitOfWork unitOfWork,
    IAuditService auditService,
    ICurrentUserService currentUserService,
    IFeatureManager featureManager,
    IDateTimeProvider dateTimeProvider,
    IOptions<RiskScoringOptions> options)
    : ICommandHandler<PromoteRiskModelCommand, RiskModelDto>
{
    private readonly RiskScoringOptions _options = options.Value;

    public async Task<ServiceResult<RiskModelDto>> Handle(
        PromoteRiskModelCommand request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.RiskScoring))
            return ServiceResult<RiskModelDto>.Failure("قابلیت امتیازدهی ریسک غیرفعال است.");

        var model = await repository.GetModelByIdAsync(RiskModelId.From(request.ModelId), ct);
        if (model is null)
            return ServiceResult<RiskModelDto>.NotFound("مدل ریسک یافت نشد.");

        var now = dateTimeProvider.UtcNow;
        var settings = await repository.GetSettingsAsync(ct);
        if (settings is null)
        {
            settings = RiskSettings.Create(
                _options.HoldThreshold,
                _options.MinimumLabelledOutcomes,
                _options.RetentionDays,
                true,
                now);
            await repository.AddSettingsAsync(settings, ct);
        }
        else
        {
            settings.Update(
                settings.HoldThreshold,
                settings.MinimumLabelledOutcomes,
                settings.RetentionDays,
                true,
                now);
        }

        var models = await repository.ListModelsAsync(ct);
        foreach (var other in models.Where(m => m.Id != model.Id && m.IsOperative))
        {
            other.Demote();
            repository.UpdateModel(other);
        }

        model.Promote(now);
        repository.UpdateModel(model);

        await unitOfWork.SaveChangesAsync(ct);

        await auditService.LogAsync(
            "Risk",
            "PromoteRiskModel",
            IpAddress.Unknown,
            currentUserService.UserId is null
                ? null
                : Domain.User.ValueObjects.UserId.From(currentUserService.UserId.Value),
            entityType: "RiskModel",
            entityId: model.Id.Value.ToString(),
            details: $"version={model.VersionNumber}; precision={model.Precision}; recall={model.Recall}; samples={model.SampleCount}",
            ct: ct);

        return ServiceResult<RiskModelDto>.Success(RiskMapper.ToDto(model));
    }
}
