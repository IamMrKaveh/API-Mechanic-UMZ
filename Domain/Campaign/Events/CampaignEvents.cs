using Domain.Campaign.ValueObjects;

namespace Domain.Campaign.Events;

public sealed record CampaignCreatedEvent(CampaignId CampaignId, string Name, DateTime StartAt, DateTime EndAt) : DomainEvent;

public sealed record CampaignStartedEvent(CampaignId CampaignId, string Name, DateTime StartAt, DateTime EndAt) : DomainEvent;

public sealed record CampaignEndedEvent(CampaignId CampaignId, string Name, DateTime EndAt) : DomainEvent;
