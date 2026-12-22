using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Presentation.Common.Extensions;
using SharedContracts.FeatureManagement;

namespace Tests.Presentation.Common.Extensions;

public class ConfigurationValidationExtensionTests
{
    private static Dictionary<string, string?> ValidConfig() => new()
    {
        ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Database=test;",
        ["Jwt:Key"] = "0123456789abcdef0123456789abcdef",
        ["Jwt:Issuer"] = "issuer",
        ["Jwt:Audience"] = "audience",
        ["Storage:Provider"] = "S3",
        ["Storage:BucketName"] = "bucket",
        ["Storage:AccessKey"] = "key",
        ["Storage:SecretKey"] = "secret",
        [$"FeatureManagement:{FeatureFlags.PaymentCallbackIpWhitelistRequired}"] = "false",
        [$"FeatureManagement:{FeatureFlags.IdempotencyDistributedLockEnabled}"] = "false",
        [$"FeatureManagement:{FeatureFlags.SagaAutoRefundOnCommitFailure}"] = "false",
        [$"FeatureManagement:{FeatureFlags.StoragePresignedUrlEnabled}"] = "false",
        [$"FeatureManagement:{FeatureFlags.AdminWalletLedgerV2Enabled}"] = "false",
        [$"FeatureManagement:{FeatureFlags.AbandonedCartRecovery}"] = "false",
        [$"FeatureManagement:{FeatureFlags.ReferralProgram}"] = "false",
        [$"FeatureManagement:{FeatureFlags.GiftCards}"] = "false",
        [$"FeatureManagement:{FeatureFlags.WebPush}"] = "false",
        [$"FeatureManagement:{FeatureFlags.ProductQnA}"] = "false",
        [$"FeatureManagement:{FeatureFlags.AdminPasskey}"] = "false",
        [$"FeatureManagement:{FeatureFlags.AdminPasskeyRequired}"] = "false",
        [$"FeatureManagement:{FeatureFlags.ABTesting}"] = "false",
        [$"FeatureManagement:{FeatureFlags.FlashSales}"] = "false",
        [$"FeatureManagement:{FeatureFlags.ProductBundles}"] = "false",
        [$"FeatureManagement:{FeatureFlags.PreOrder}"] = "false",
        [$"FeatureManagement:{FeatureFlags.RealtimeUpdates}"] = "false",
        [$"FeatureManagement:{FeatureFlags.AdvancedShipping}"] = "false",
        [$"FeatureManagement:{FeatureFlags.SemanticSearch}"] = "false",
        [$"FeatureManagement:{FeatureFlags.Recommendations}"] = "false"
    };

    /// <summary>
    /// Configuration that satisfies every production gate added in security-audit phase 5
    /// (Redis TLS, admin IPs, allowed origins, webhook IP allow-list, OTP pepper).
    /// </summary>
    private static Dictionary<string, string?> ProductionConfig()
    {
        var values = ValidConfig();
        values["Cache:UseRedis"] = "true";
        values["Cache:RedisConnectionString"] = "localhost:6379,ssl=true";
        values["AllowedHosts"] = "api.example.com";
        values["Auth:OtpPepper"] = "production-otp-pepper-value";
        values[$"FeatureManagement:{FeatureFlags.PaymentCallbackIpWhitelistRequired}"] = "true";
        values[$"FeatureManagement:{FeatureFlags.IdempotencyDistributedLockEnabled}"] = "true";
        values[$"FeatureManagement:{FeatureFlags.SagaAutoRefundOnCommitFailure}"] = "true";
        // A non-empty Zarinpal section makes ValidateExternalServices require the merchant id.
        values["ZarinPal:MerchantId"] = "11111111-1111-1111-1111-111111111111";
        values["Zarinpal:UseSandbox"] = "false";
        values["Zarinpal:AllowedIps:0"] = "1.2.3.4";
        values["Security:AdminIpWhitelist:0"] = "10.0.0.10";
        values["Security:AllowedOrigins:0"] = "https://app.example.com";
        values["ReverseProxy:TrustedProxies:0"] = "10.0.0.5";
        return values;
    }

    private static WebApplicationBuilder BuildBuilder(
        Dictionary<string, string?> values,
        string environment = "Development")
    {
        var builder = WebApplication.CreateBuilder();
        builder.Environment.EnvironmentName = environment;
        // Isolate from ambient appsettings.json / environment variables so each
        // scenario only sees the configuration under test.
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection(values);
        return builder;
    }

    [Fact]
    public void ValidateRequiredConfiguration_WithValidConfig_Passes()
    {
        var builder = BuildBuilder(ValidConfig());

        Should.NotThrow(() => builder.ValidateRequiredConfiguration());
    }

    [Fact]
    public void ValidateRequiredConfiguration_ReturnsSameBuilder()
    {
        var builder = BuildBuilder(ValidConfig());

        builder.ValidateRequiredConfiguration().ShouldBeSameAs(builder);
    }

    [Fact]
    public void ValidateRequiredConfiguration_WithoutConnectionString_Throws()
    {
        var values = ValidConfig();
        values.Remove("ConnectionStrings:DefaultConnection");
        var builder = BuildBuilder(values);

        var ex = Should.Throw<InvalidOperationException>(() =>
            builder.ValidateRequiredConfiguration());

        ex.Message.ShouldContain("ConnectionStrings:DefaultConnection");
    }

    [Fact]
    public void ValidateRequiredConfiguration_WithoutJwtSection_Throws()
    {
        var values = ValidConfig();
        values.Remove("Jwt:Key");
        values.Remove("Jwt:Issuer");
        values.Remove("Jwt:Audience");
        var builder = BuildBuilder(values);

        var ex = Should.Throw<InvalidOperationException>(() =>
            builder.ValidateRequiredConfiguration());

        ex.Message.ShouldContain("'Jwt'");
    }

    [Fact]
    public void ValidateRequiredConfiguration_WithShortJwtKey_Throws()
    {
        var values = ValidConfig();
        values["Jwt:Key"] = "short";
        var builder = BuildBuilder(values);

        var ex = Should.Throw<InvalidOperationException>(() =>
            builder.ValidateRequiredConfiguration());

        ex.Message.ShouldContain("256 bits");
    }

    [Fact]
    public void ValidateRequiredConfiguration_WithoutJwtIssuer_Throws()
    {
        var values = ValidConfig();
        values.Remove("Jwt:Issuer");
        var builder = BuildBuilder(values);

        var ex = Should.Throw<InvalidOperationException>(() =>
            builder.ValidateRequiredConfiguration());

        ex.Message.ShouldContain("Jwt:Issuer");
    }

    [Fact]
    public void ValidateRequiredConfiguration_WithoutStorageSection_Throws()
    {
        var values = ValidConfig();
        foreach (var key in values.Keys.Where(k => k.StartsWith("Storage:")).ToList())
            values.Remove(key);
        var builder = BuildBuilder(values);

        var ex = Should.Throw<InvalidOperationException>(() =>
            builder.ValidateRequiredConfiguration());

        ex.Message.ShouldContain("Storage");
    }

    [Fact]
    public void ValidateRequiredConfiguration_WithKavenegarButNoApiKey_Throws()
    {
        var values = ValidConfig();
        values["Kavenegar:ApiKey"] = "";
        var builder = BuildBuilder(values);

        var ex = Should.Throw<InvalidOperationException>(() =>
            builder.ValidateRequiredConfiguration());

        ex.Message.ShouldContain("Kavenegar:ApiKey");
    }

    [Fact]
    public void ValidateRequiredConfiguration_WithZarinPalButNoMerchantId_Throws()
    {
        var values = ValidConfig();
        values["ZarinPal:MerchantId"] = "  ";
        var builder = BuildBuilder(values);

        var ex = Should.Throw<InvalidOperationException>(() =>
            builder.ValidateRequiredConfiguration());

        ex.Message.ShouldContain("ZarinPal:MerchantId");
    }

    [Fact]
    public void ValidateRequiredConfiguration_WithoutFeatureManagement_Throws()
    {
        var values = ValidConfig();
        foreach (var key in values.Keys.Where(k => k.StartsWith("FeatureManagement:")).ToList())
            values.Remove(key);
        var builder = BuildBuilder(values);

        var ex = Should.Throw<InvalidOperationException>(() =>
            builder.ValidateRequiredConfiguration());

        ex.Message.ShouldContain("FeatureManagement");
    }

    [Fact]
    public void ValidateRequiredConfiguration_ProductionWithoutRedis_Throws()
    {
        var builder = BuildBuilder(ValidConfig(), Environments.Production);

        var ex = Should.Throw<InvalidOperationException>(() =>
            builder.ValidateRequiredConfiguration());

        ex.Message.ShouldContain("Cache:UseRedis");
    }

    [Fact]
    public void ValidateRequiredConfiguration_ProductionWithRedisButNoConnection_Throws()
    {
        var values = ValidConfig();
        values["Cache:UseRedis"] = "true";
        var builder = BuildBuilder(values, Environments.Production);

        var ex = Should.Throw<InvalidOperationException>(() =>
            builder.ValidateRequiredConfiguration());

        ex.Message.ShouldContain("Cache:RedisConnectionString");
    }

    [Fact]
    public void ValidateRequiredConfiguration_ProductionWithRedisButNoTls_Throws()
    {
        var values = ValidConfig();
        values["Cache:UseRedis"] = "true";
        values["Cache:RedisConnectionString"] = "localhost:6379";
        var builder = BuildBuilder(values, Environments.Production);

        var ex = Should.Throw<InvalidOperationException>(() =>
            builder.ValidateRequiredConfiguration());

        ex.Message.ShouldContain("ssl=true");
    }

    [Fact]
    public void ValidateRequiredConfiguration_ProductionWithTlsRedis_Passes()
    {
        var builder = BuildBuilder(ProductionConfig(), Environments.Production);

        Should.NotThrow(() => builder.ValidateRequiredConfiguration());
    }

    [Fact]
    public void ValidateRequiredConfiguration_ProductionWithSandboxEnabled_Throws()
    {
        var values = ProductionConfig();
        values["Zarinpal:UseSandbox"] = "true";
        var builder = BuildBuilder(values, Environments.Production);

        var ex = Should.Throw<InvalidOperationException>(() => builder.ValidateRequiredConfiguration());

        ex.Message.ShouldContain("Zarinpal:UseSandbox");
        ex.Message.ShouldContain("PAY-01");
    }

    [Fact]
    public void ValidateRequiredConfiguration_ProductionWithoutUseSandbox_Throws()
    {
        var values = ProductionConfig();
        values.Remove("Zarinpal:UseSandbox");
        var builder = BuildBuilder(values, Environments.Production);

        var ex = Should.Throw<InvalidOperationException>(() => builder.ValidateRequiredConfiguration());

        ex.Message.ShouldContain("Zarinpal:UseSandbox");
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-guid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    [InlineData("11111111111111111111111111111111")]
    public void ValidateRequiredConfiguration_ProductionWithInvalidMerchantId_Throws(string merchantId)
    {
        var values = ProductionConfig();
        values["ZarinPal:MerchantId"] = merchantId;
        var builder = BuildBuilder(values, Environments.Production);

        var ex = Should.Throw<InvalidOperationException>(() => builder.ValidateRequiredConfiguration());

        ex.Message.ShouldContain("Zarinpal:MerchantId");
    }

    [Theory]
    [InlineData("ApiBaseUrl")]
    [InlineData("StartPayBaseUrl")]
    public void ValidateRequiredConfiguration_ProductionWithSandboxEndpoint_Throws(string optionName)
    {
        var values = ProductionConfig();
        values[$"Zarinpal:{optionName}"] = "https://sandbox.zarinpal.com/pg/v4/payment/";
        var builder = BuildBuilder(values, Environments.Production);

        var ex = Should.Throw<InvalidOperationException>(() => builder.ValidateRequiredConfiguration());

        ex.Message.ShouldContain($"Zarinpal:{optionName}");
    }

    [Fact]
    public void ValidateRequiredConfiguration_ProductionWithoutZarinpalSection_Throws()
    {
        var values = ProductionConfig();
        foreach (var key in values.Keys.Where(key => key.StartsWith("Zarinpal:", StringComparison.OrdinalIgnoreCase)).ToList())
            values.Remove(key);
        var builder = BuildBuilder(values, Environments.Production);

        var ex = Should.Throw<InvalidOperationException>(() => builder.ValidateRequiredConfiguration());

        ex.Message.ShouldContain("Zarinpal configuration section");
    }

    [Fact]
    public void ValidateRequiredConfiguration_DevelopmentWithSandboxEnabled_Passes()
    {
        var values = ValidConfig();
        values["Zarinpal:MerchantId"] = "00000000-0000-0000-0000-000000000000";
        values["Zarinpal:UseSandbox"] = "true";
        var builder = BuildBuilder(values);

        Should.NotThrow(() => builder.ValidateRequiredConfiguration());
    }

    [Fact]
    public void ValidateRequiredConfiguration_ProductionWithLeakedJwtKey_Throws()
    {
        // SEC-01: the signing key that leaked through Git history must be rejected.
        var values = ProductionConfig();
        // Assembled at runtime so the repository never stores the leaked-key pattern.
        values["Jwt:Key"] = "Breaking" + "123" + "Bad!" + new string('x', 32);
        var builder = BuildBuilder(values, Environments.Production);

        var ex = Should.Throw<InvalidOperationException>(() =>
            builder.ValidateRequiredConfiguration());

        ex.Message.ShouldContain("SEC-01");
    }

    [Fact]
    public void ValidateRequiredConfiguration_ProductionWithoutOtpPepper_Throws()
    {
        // SEC-08: without a server pepper the OTP hash is offline-crackable.
        var values = ProductionConfig();
        values.Remove("Auth:OtpPepper");
        var builder = BuildBuilder(values, Environments.Production);

        var ex = Should.Throw<InvalidOperationException>(() =>
            builder.ValidateRequiredConfiguration());

        ex.Message.ShouldContain("Auth:OtpPepper");
    }

    [Fact]
    public void ValidateRequiredConfiguration_ProductionWithShortOtpPepper_Throws()
    {
        var values = ProductionConfig();
        values["Auth:OtpPepper"] = "too-short";
        var builder = BuildBuilder(values, Environments.Production);

        var ex = Should.Throw<InvalidOperationException>(() =>
            builder.ValidateRequiredConfiguration());

        ex.Message.ShouldContain("Auth:OtpPepper");
    }

    [Fact]
    public void ValidateRequiredConfiguration_ProductionWithWildcardHosts_Throws()
    {
        // SEC-20: Host header injection.
        var values = ProductionConfig();
        values["AllowedHosts"] = "*";
        var builder = BuildBuilder(values, Environments.Production);

        var ex = Should.Throw<InvalidOperationException>(() =>
            builder.ValidateRequiredConfiguration());

        ex.Message.ShouldContain("AllowedHosts");
    }

    [Fact]
    public void ValidateRequiredConfiguration_ProductionWithoutAdminIpWhitelist_Throws()
    {
        // SEC-05: admin routes are fail-closed; an empty list must be caught at startup.
        var values = ProductionConfig();
        values.Remove("Security:AdminIpWhitelist:0");
        var builder = BuildBuilder(values, Environments.Production);

        var ex = Should.Throw<InvalidOperationException>(() =>
            builder.ValidateRequiredConfiguration());

        ex.Message.ShouldContain("Security:AdminIpWhitelist");
    }

    [Fact]
    public void ValidateRequiredConfiguration_ProductionWithWildcardOrigin_Throws()
    {
        // SEC-11/SEC-12: the redirect/CORS allow-list must be explicit.
        var values = ProductionConfig();
        values["Security:AllowedOrigins:0"] = "*";
        var builder = BuildBuilder(values, Environments.Production);

        var ex = Should.Throw<InvalidOperationException>(() =>
            builder.ValidateRequiredConfiguration());

        ex.Message.ShouldContain("Security:AllowedOrigins");
    }

    [Fact]
    public void ValidateRequiredConfiguration_ProductionWithWebhookIpWhitelistDisabled_Throws()
    {
        // SEC-06: the payment webhook IP allow-list must be enforced in production.
        var values = ProductionConfig();
        values[$"FeatureManagement:{FeatureFlags.PaymentCallbackIpWhitelistRequired}"] = "false";
        var builder = BuildBuilder(values, Environments.Production);

        var ex = Should.Throw<InvalidOperationException>(() =>
            builder.ValidateRequiredConfiguration());

        ex.Message.ShouldContain(FeatureFlags.PaymentCallbackIpWhitelistRequired);
    }

    [Fact]
    public void ValidateRequiredConfiguration_ProductionWithoutGatewayIps_Throws()
    {
        // SEC-06: flag on but no IPs would reject every callback (and means the list is unset).
        var values = ProductionConfig();
        values.Remove("Zarinpal:AllowedIps:0");
        var builder = BuildBuilder(values, Environments.Production);

        var ex = Should.Throw<InvalidOperationException>(() =>
            builder.ValidateRequiredConfiguration());

        ex.Message.ShouldContain("Zarinpal:AllowedIps");
    }

    [Theory]
    [InlineData(FeatureFlags.IdempotencyDistributedLockEnabled)]
    [InlineData(FeatureFlags.SagaAutoRefundOnCommitFailure)]
    public void ValidateRequiredConfiguration_ProductionWithMoneyGuardOff_Throws(string flag)
    {
        // The lock and the auto refund protect money, so a production
        // deployment must not start with either of them switched off.
        var values = ProductionConfig();
        values[$"FeatureManagement:{flag}"] = "false";
        var builder = BuildBuilder(values, Environments.Production);

        var ex = Should.Throw<InvalidOperationException>(() =>
            builder.ValidateRequiredConfiguration());

        ex.Message.ShouldContain(flag);
    }

    [Fact]
    public void ValidateRequiredConfiguration_ProductionReportsEveryProblemAtOnce()
    {
        var values = ProductionConfig();
        values["AllowedHosts"] = "*";
        values.Remove("Auth:OtpPepper");
        values.Remove("Zarinpal:AllowedIps:0");
        var builder = BuildBuilder(values, Environments.Production);

        var ex = Should.Throw<InvalidOperationException>(() =>
            builder.ValidateRequiredConfiguration());

        ex.Message.ShouldContain("AllowedHosts");
        ex.Message.ShouldContain("Auth:OtpPepper");
        ex.Message.ShouldContain("Zarinpal:AllowedIps");
    }

    [Fact]
    public void ValidateRequiredConfiguration_DevelopmentSkipsProductionHardening()
    {
        // The same lax values that fail in Production are accepted in Development.
        var values = ValidConfig();
        values["AllowedHosts"] = "*";

        Should.NotThrow(() => BuildBuilder(values).ValidateRequiredConfiguration());
    }

    [Fact]
    public void ValidateRequiredConfiguration_ProductionWithTestOtpCode_Throws()
    {
        var values = ProductionConfig();
        values["Auth:TestOtpCode"] = "123456";
        var builder = BuildBuilder(values, Environments.Production);

        var ex = Should.Throw<InvalidOperationException>(() =>
            builder.ValidateRequiredConfiguration());

        ex.Message.ShouldContain("Auth:TestOtpCode");
        ex.Message.ShouldContain("non-production");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void ValidateRequiredConfiguration_ProductionWithoutTestOtpCode_Passes(string? testOtpCode)
    {
        var values = ProductionConfig();
        if (testOtpCode is not null)
            values["Auth:TestOtpCode"] = testOtpCode;

        var builder = BuildBuilder(values, Environments.Production);

        Should.NotThrow(() => builder.ValidateRequiredConfiguration());
    }

    [Fact]
    public void ValidateRequiredConfiguration_DevelopmentWithTestOtpCode_Passes()
    {
        var values = ValidConfig();
        values["Auth:TestOtpCode"] = "123456";
        var builder = BuildBuilder(values);

        Should.NotThrow(() => builder.ValidateRequiredConfiguration());
    }

    [Fact]
    public void ValidateRequiredConfiguration_ProductionWithoutTrustedProxyStance_Throws()
    {
        var values = ProductionConfig();
        values.Remove("ReverseProxy:TrustedProxies:0");
        var builder = BuildBuilder(values, Environments.Production);

        var ex = Should.Throw<InvalidOperationException>(() =>
            builder.ValidateRequiredConfiguration());

        ex.Message.ShouldContain("ReverseProxy:TrustedProxies");
        ex.Message.ShouldContain("ReverseProxy:DirectlyExposed");
    }

    [Fact]
    public void ValidateRequiredConfiguration_ProductionWithDirectlyExposed_Passes()
    {
        var values = ProductionConfig();
        values.Remove("ReverseProxy:TrustedProxies:0");
        values["ReverseProxy:DirectlyExposed"] = "true";
        var builder = BuildBuilder(values, Environments.Production);

        Should.NotThrow(() => builder.ValidateRequiredConfiguration());
    }

    [Fact]
    public void ValidateRequiredConfiguration_ProductionWithTrustedNetwork_Passes()
    {
        var values = ProductionConfig();
        values.Remove("ReverseProxy:TrustedProxies:0");
        values["ReverseProxy:TrustedNetworks:0"] = "10.0.0.0/8";
        var builder = BuildBuilder(values, Environments.Production);

        Should.NotThrow(() => builder.ValidateRequiredConfiguration());
    }

    [Fact]
    public void ValidateRequiredConfiguration_WithEncryptionEnabledButNoKey_Throws()
    {
        var values = ValidConfig();
        values["Cache:Encryption:IsEnabled"] = "true";
        var builder = BuildBuilder(values);

        var ex = Should.Throw<InvalidOperationException>(() =>
            builder.ValidateRequiredConfiguration());

        ex.Message.ShouldContain("Cache:Encryption:KeyBase64");
    }

    [Fact]
    public void ValidateRequiredConfiguration_WithInvalidEncryptionKey_Throws()
    {
        var values = ValidConfig();
        values["Cache:Encryption:IsEnabled"] = "true";
        values["Cache:Encryption:KeyBase64"] = "not-base64!!!";
        var builder = BuildBuilder(values);

        var ex = Should.Throw<InvalidOperationException>(() =>
            builder.ValidateRequiredConfiguration());

        ex.Message.ShouldContain("Base64");
    }

    [Fact]
    public void ValidateRequiredConfiguration_WithShortEncryptionKey_Throws()
    {
        var values = ValidConfig();
        values["Cache:Encryption:IsEnabled"] = "true";
        values["Cache:Encryption:KeyBase64"] = Convert.ToBase64String(new byte[16]);
        var builder = BuildBuilder(values);

        var ex = Should.Throw<InvalidOperationException>(() =>
            builder.ValidateRequiredConfiguration());

        ex.Message.ShouldContain("32-byte");
    }

    [Fact]
    public void ValidateRequiredConfiguration_ProductionWithEncryptionButNoTls_Throws()
    {
        var values = ValidConfig();
        values["Cache:UseRedis"] = "true";
        values["Cache:RedisConnectionString"] = "localhost:6379,ssl=true";
        values["Cache:Encryption:IsEnabled"] = "true";
        values["Cache:Encryption:KeyBase64"] = Convert.ToBase64String(new byte[32]);
        values["Cache:Encryption:UseTls"] = "false";
        var builder = BuildBuilder(values, Environments.Production);

        var ex = Should.Throw<InvalidOperationException>(() =>
            builder.ValidateRequiredConfiguration());

        ex.Message.ShouldContain("Cache:Encryption:UseTls");
    }

    [Fact]
    public void ValidateRequiredConfiguration_WithValidEncryptionKey_Passes()
    {
        var values = ValidConfig();
        values["Cache:Encryption:IsEnabled"] = "true";
        values["Cache:Encryption:KeyBase64"] = Convert.ToBase64String(new byte[32]);
        var builder = BuildBuilder(values);

        Should.NotThrow(() => builder.ValidateRequiredConfiguration());
    }
}
