using Application.Audit.Contracts;
using Application.Common.Interfaces;
using Application.Risk.Contracts;
using Application.Risk.Features.Shared;
using Application.Risk.Options;
using Domain.Risk.Aggregates;
using Domain.Risk.Interfaces;
using Microsoft.Extensions.Options;
using Microsoft.FeatureManagement;
using SharedContracts.FeatureManagement;
using SharedKernel.Abstractions.Interfaces;
using SharedKernel.Exceptions;

namespace Application.Risk.Features.Commands.UpdateRiskSettings;

public sealed record UpdateRiskSettingsCommand(
    int HoldThreshold,
    int MinimumLabelledOutcomes,
    int RetentionDays,
    bool ModelOperative) : ICommand<RiskSettingsDto>;

public sealed class UpdateRiskSettingsHandler(
    IRiskRepository repository,
    IUnitOfWork unitOfWork,
    IAuditService auditService,
    ICurrentUserService currentUserService,
    IFeatureManager featureManager,
    IDateTimeProvider dateTimeProvider,
    IOptions<RiskScoringOptions> options)
    : ICommandHandler<UpdateRiskSettingsCommand, RiskSettingsDto>
{
    private readonly RiskScoringOptions _options = options.Value;

    public async Task<ServiceResult<RiskSettingsDto>> Handle(
        UpdateRiskSettingsCommand request,
        CancellationToken ct)
    {
        if (!await featureManager.IsEnabledAsync(FeatureFlags.RiskScoring))
            return ServiceResult<RiskSettingsDto>.Failure("قابلیت امتیازدهی ریسک غیرفعال است.");

        if (request.ModelOperative && await repository.GetOperativeModelAsync(ct) is null)
        {
            return ServiceResult<RiskSettingsDto>.Failure(
                "برای فعال‌سازی امتیاز مدل به‌عنوان امتیاز عملیاتی ابتدا یک مدل آموزش‌دیده را ترفیع دهید.",
                ErrorType.BusinessRule);
        }

        var settings = await repository.GetSettingsAsync(ct);
        var now = dateTimeProvider.UtcNow;

        try
        {
            if (settings is null)
            {
                settings = RiskSettings.Create(
                    request.HoldThreshold,
                    request.MinimumLabelledOutcomes,
                    request.RetentionDays,
                    request.ModelOperative,
                    now);
                await repository.AddSettingsAsync(settings, ct);
            }
            else
            {
                settings.Update(
                    request.HoldThreshold,
                    request.MinimumLabelledOutcomes,
                    request.RetentionDays,
                    request.ModelOperative,
                    now);
            }
        }
        catch (DomainException ex)
        {
            return ServiceResult<RiskSettingsDto>.Failure(ex.Message, ErrorType.BusinessRule);
        }

        await unitOfWork.SaveChangesAsync(ct);

        await auditService.LogAsync(
            "Risk",
            "UpdateRiskSettings",
            IpAddress.Unknown,
            currentUserService.UserId is null
                ? null
                : Domain.User.ValueObjects.UserId.From(currentUserService.UserId.Value),
            entityType: "RiskSettings",
            entityId: settings.Id.Value.ToString(),
            details: $"holdThreshold={settings.HoldThreshold}; minimumLabelledOutcomes={settings.MinimumLabelledOutcomes}; retentionDays={settings.RetentionDays}; modelOperative={settings.ModelOperative}",
            ct: ct);

        return ServiceResult<RiskSettingsDto>.Success(RiskMapper.ToDto(settings, _options));
    }
}
