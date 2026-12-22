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
        FeatureFlags.AbandonedCartRecovery.ShouldBe("AbandonedCartRecovery");
        FeatureFlags.ReferralProgram.ShouldBe("ReferralProgram");
        FeatureFlags.GiftCards.ShouldBe("GiftCards");
        FeatureFlags.WebPush.ShouldBe("WebPush");
        FeatureFlags.ProductQnA.ShouldBe("ProductQnA");
        FeatureFlags.AdminPasskey.ShouldBe("AdminPasskey");
        FeatureFlags.AdminPasskeyRequired.ShouldBe("AdminPasskeyRequired");
    }

    [Fact]
    public void All_ContainsAllTwelveFlags()
    {
        var all = FeatureFlags.All;

        all.Count.ShouldBe(12);
        all.ShouldContain(FeatureFlags.PaymentCallbackIpWhitelistRequired);
        all.ShouldContain(FeatureFlags.IdempotencyDistributedLockEnabled);
        all.ShouldContain(FeatureFlags.SagaAutoRefundOnCommitFailure);
        all.ShouldContain(FeatureFlags.StoragePresignedUrlEnabled);
        all.ShouldContain(FeatureFlags.AdminWalletLedgerV2Enabled);
        all.ShouldContain(FeatureFlags.AbandonedCartRecovery);
        all.ShouldContain(FeatureFlags.ReferralProgram);
        all.ShouldContain(FeatureFlags.GiftCards);
        all.ShouldContain(FeatureFlags.WebPush);
        all.ShouldContain(FeatureFlags.ProductQnA);
        all.ShouldContain(FeatureFlags.AdminPasskey);
        all.ShouldContain(FeatureFlags.AdminPasskeyRequired);
    }

    [Fact]
    public void All_ContainsDistinctValues()
    {
        FeatureFlags.All.Distinct().Count().ShouldBe(FeatureFlags.All.Count);
    }
}
