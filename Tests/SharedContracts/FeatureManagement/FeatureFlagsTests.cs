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
        FeatureFlags.ABTesting.ShouldBe("ABTesting");
        FeatureFlags.FlashSales.ShouldBe("FlashSales");
        FeatureFlags.ProductBundles.ShouldBe("ProductBundles");
        FeatureFlags.PreOrder.ShouldBe("PreOrder");
        FeatureFlags.RealtimeUpdates.ShouldBe("RealtimeUpdates");
        FeatureFlags.AdvancedShipping.ShouldBe("AdvancedShipping");
        FeatureFlags.SemanticSearch.ShouldBe("SemanticSearch");
        FeatureFlags.Recommendations.ShouldBe("Recommendations");
        FeatureFlags.TaxInvoice.ShouldBe("TaxInvoice");
        FeatureFlags.Loyalty.ShouldBe("Loyalty");
        FeatureFlags.PurchasePlanning.ShouldBe("PurchasePlanning");
        FeatureFlags.DynamicPricing.ShouldBe("DynamicPricing");
        FeatureFlags.RiskScoring.ShouldBe("RiskScoring");
        FeatureFlags.AiAssistant.ShouldBe("AiAssistant");
        FeatureFlags.Marketplace.ShouldBe("Marketplace");
    }

    [Fact]
    public void All_ContainsEveryFlag()
    {
        var all = FeatureFlags.All;

        all.Count.ShouldBe(27);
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
        all.ShouldContain(FeatureFlags.ABTesting);
        all.ShouldContain(FeatureFlags.FlashSales);
        all.ShouldContain(FeatureFlags.ProductBundles);
        all.ShouldContain(FeatureFlags.PreOrder);
        all.ShouldContain(FeatureFlags.RealtimeUpdates);
        all.ShouldContain(FeatureFlags.AdvancedShipping);
        all.ShouldContain(FeatureFlags.SemanticSearch);
        all.ShouldContain(FeatureFlags.Recommendations);
        all.ShouldContain(FeatureFlags.TaxInvoice);
        all.ShouldContain(FeatureFlags.Loyalty);
        all.ShouldContain(FeatureFlags.PurchasePlanning);
        all.ShouldContain(FeatureFlags.DynamicPricing);
        all.ShouldContain(FeatureFlags.RiskScoring);
        all.ShouldContain(FeatureFlags.AiAssistant);
        all.ShouldContain(FeatureFlags.Marketplace);
    }

    [Fact]
    public void All_ContainsDistinctValues()
    {
        FeatureFlags.All.Distinct().Count().ShouldBe(FeatureFlags.All.Count);
    }
}
