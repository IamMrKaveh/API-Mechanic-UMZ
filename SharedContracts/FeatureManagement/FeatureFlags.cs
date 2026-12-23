namespace SharedContracts.FeatureManagement;

public static class FeatureFlags
{
    public const string PaymentCallbackIpWhitelistRequired = "Payment.Callback.IpWhitelistRequired";
    public const string IdempotencyDistributedLockEnabled = "Idempotency.DistributedLock.Enabled";
    public const string SagaAutoRefundOnCommitFailure = "Saga.AutoRefundOnCommitFailure";
    public const string StoragePresignedUrlEnabled = "Storage.PresignedUrl.Enabled";
    public const string AdminWalletLedgerV2Enabled = "AdminWallet.LedgerV2Enabled";
    public const string AbandonedCartRecovery = "AbandonedCartRecovery";
    public const string ReferralProgram = "ReferralProgram";
    public const string GiftCards = "GiftCards";
    public const string WebPush = "WebPush";
    public const string ProductQnA = "ProductQnA";
    public const string AdminPasskey = "AdminPasskey";
    public const string AdminPasskeyRequired = "AdminPasskeyRequired";
    public const string ABTesting = "ABTesting";
    public const string FlashSales = "FlashSales";
    public const string ProductBundles = "ProductBundles";
    public const string PreOrder = "PreOrder";
    public const string RealtimeUpdates = "RealtimeUpdates";
    public const string AdvancedShipping = "AdvancedShipping";
    public const string SemanticSearch = "SemanticSearch";
    public const string Recommendations = "Recommendations";
    public const string TaxInvoice = "TaxInvoice";
    public const string Loyalty = "Loyalty";
    public const string PurchasePlanning = "PurchasePlanning";
    public const string DynamicPricing = "DynamicPricing";
    public const string RiskScoring = "RiskScoring";
    public const string AiAssistant = "AiAssistant";
    public const string Marketplace = "Marketplace";

    public static IReadOnlyList<string> All { get; } =
    [
        PaymentCallbackIpWhitelistRequired,
        IdempotencyDistributedLockEnabled,
        SagaAutoRefundOnCommitFailure,
        StoragePresignedUrlEnabled,
        AdminWalletLedgerV2Enabled,
        AbandonedCartRecovery,
        ReferralProgram,
        GiftCards,
        WebPush,
        ProductQnA,
        AdminPasskey,
        AdminPasskeyRequired,
        ABTesting,
        FlashSales,
        ProductBundles,
        PreOrder,
        RealtimeUpdates,
        AdvancedShipping,
        SemanticSearch,
        Recommendations,
        TaxInvoice,
        Loyalty,
        PurchasePlanning,
        DynamicPricing,
        RiskScoring,
        AiAssistant,
        Marketplace
    ];
}
