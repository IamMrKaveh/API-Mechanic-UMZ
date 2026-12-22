namespace Domain.Campaign.ValueObjects;

public sealed record CampaignId : StronglyTypedId<CampaignId>
{
    private CampaignId(Guid value) : base(value) { }

    public static implicit operator Guid(CampaignId id) => id.Value;
}

public sealed record CampaignTargetId : StronglyTypedId<CampaignTargetId>
{
    private CampaignTargetId(Guid value) : base(value) { }

    public static implicit operator Guid(CampaignTargetId id) => id.Value;
}

public sealed record CampaignQuotaId : StronglyTypedId<CampaignQuotaId>
{
    private CampaignQuotaId(Guid value) : base(value) { }

    public static implicit operator Guid(CampaignQuotaId id) => id.Value;
}

public sealed record CampaignClaimId : StronglyTypedId<CampaignClaimId>
{
    private CampaignClaimId(Guid value) : base(value) { }

    public static implicit operator Guid(CampaignClaimId id) => id.Value;
}
