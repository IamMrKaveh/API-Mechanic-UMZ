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
        AdminPasskeyRequired
    ];
}
