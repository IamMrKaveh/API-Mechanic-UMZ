namespace Domain.Campaign.Enums;

public enum CampaignStatus
{
    Draft = 0,
    Scheduled = 1,
    Active = 2,
    Ended = 3,
    Cancelled = 4
}

public enum CampaignDiscountType
{
    Percentage = 0,
    FixedPrice = 1
}

public enum CampaignTargetType
{
    Variant = 0,
    Product = 1,
    Category = 2
}
