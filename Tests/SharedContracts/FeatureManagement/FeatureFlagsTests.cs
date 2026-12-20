using SharedContracts.FeatureManagement;

namespace Tests.SharedContracts.FeatureManagement;

public class FeatureFlagsTests
{
    [Fact]
    public void FlagNames_HaveExpectedValues()
    {
        FeatureFlags.PaymentCallbackIpWhitelistRequired.ShouldBe("Payment.Callback.IpWhitelistRequired");
        FeatureFlags.IdempotencyDistributedLockEnabled.ShouldBe("Idempotency.DistributedLock.Enabled");
        FeatureFlags.SagaAutoRefundOnCommitFailure.ShouldBe("Saga.AutoRefundOnCommitFailure");
        FeatureFlags.StoragePresignedUrlEnabled.ShouldBe("Storage.PresignedUrl.Enabled");
        FeatureFlags.AdminWalletLedgerV2Enabled.ShouldBe("AdminWallet.LedgerV2Enabled");
    }

    [Fact]
    public void All_ContainsAllFiveFlags()
    {
        var all = FeatureFlags.All;

        all.Count.ShouldBe(5);
        all.ShouldContain(FeatureFlags.PaymentCallbackIpWhitelistRequired);
        all.ShouldContain(FeatureFlags.IdempotencyDistributedLockEnabled);
        all.ShouldContain(FeatureFlags.SagaAutoRefundOnCommitFailure);
        all.ShouldContain(FeatureFlags.StoragePresignedUrlEnabled);
        all.ShouldContain(FeatureFlags.AdminWalletLedgerV2Enabled);
    }

    [Fact]
    public void All_ContainsDistinctValues()
    {
        FeatureFlags.All.Distinct().Count().ShouldBe(FeatureFlags.All.Count);
    }
}
