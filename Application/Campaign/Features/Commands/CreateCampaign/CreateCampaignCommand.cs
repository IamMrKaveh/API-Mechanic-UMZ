using Application.Campaign.Features.Shared;
using Domain.Campaign.Enums;

namespace Application.Campaign.Features.Commands.CreateCampaign;

public sealed record CampaignTargetInput(string TargetType, Guid TargetId);

public sealed record CampaignQuotaInput(Guid VariantId, int Quota);

public sealed record CreateCampaignCommand(
    string Name,
    string? Description,
    DateTime StartAt,
    DateTime EndAt,
    int Priority,
    string DiscountType,
    decimal DiscountValue,
    int? PerUserLimit,
    bool AllowDiscountCodes,
    IReadOnlyList<CampaignTargetInput> Targets,
    IReadOnlyList<CampaignQuotaInput> Quotas) : ICommand<CampaignDto>;
