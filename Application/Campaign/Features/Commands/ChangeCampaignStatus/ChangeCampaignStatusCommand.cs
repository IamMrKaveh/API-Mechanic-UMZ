using Application.Campaign.Features.Shared;

namespace Application.Campaign.Features.Commands.ChangeCampaignStatus;

public sealed record ChangeCampaignStatusCommand(Guid Id, string Action) : ICommand<CampaignDto>;
