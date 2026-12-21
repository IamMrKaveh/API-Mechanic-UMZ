using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Presentation.Common.Extensions;
using Tests.Security;

namespace Tests.Presentation.Common.Extensions;

public class ProductionConfigurationGateTests
{
    private static WebApplicationBuilder BuildProductionBuilder(IDictionary<string, string?> overrides)
    {
        var builder = WebApplication.CreateBuilder();
        builder.Environment.EnvironmentName = Environments.Production;
        builder.Configuration.Sources.Clear();

        var root = SecurityInvariantHelpers.RepositoryRoot();
        builder.Configuration
            .AddJsonFile(Path.Combine(root, "Presentation", "appsettings.json"))
            .AddJsonFile(Path.Combine(root, "Presentation", "appsettings.Production.json"))
            .AddInMemoryCollection(overrides);

        return builder;
    }

    private static Dictionary<string, string?> SecretEnvironment() => new()
    {
        ["ConnectionStrings:DefaultConnection"] = "Host=db;Database=ledka;Username=app;Password=secret",
        ["ConnectionStrings:Redis"] = "redis:6380,password=secret,ssl=true",
        ["Jwt:Key"] = "0123456789abcdef0123456789abcdef0123456789abcdef",
        ["Storage:AccessKey"] = "access-key",
        ["Storage:SecretKey"] = "secret-key",
        ["Kavenegar:ApiKey"] = "sms-key",
        ["Zarinpal:MerchantId"] = "11111111-1111-1111-1111-111111111111"
    };

    private static Dictionary<string, string?> CompleteProductionEnvironment()
    {
        var values = SecretEnvironment();
        values["Auth:OtpPepper"] = "production-otp-pepper-value";
        values["Zarinpal:AllowedIps:0"] = "1.2.3.4";
        values["Security:AdminIpWhitelist:0"] = "10.0.0.10";
        values["Security:AllowedOrigins:0"] = "https://app.example.com";
        values["AllowedHosts"] = "api.example.com";
        values["ReverseProxy:TrustedProxies:0"] = "10.0.0.5";
        return values;
    }

    [Fact]
    public void ProductionConfiguration_WithoutHardeningEnvironmentValues_FailsWithConfigurationError()
    {
        var builder = BuildProductionBuilder(SecretEnvironment());

        var ex = Should.Throw<InvalidOperationException>(() => builder.ValidateRequiredConfiguration());

        ex.Message.ShouldContain("Auth:OtpPepper");
        ex.Message.ShouldContain("Zarinpal:AllowedIps");
    }

    [Fact]
    public void ProductionConfiguration_WithCompleteEnvironmentValues_PassesValidation()
    {
        var builder = BuildProductionBuilder(CompleteProductionEnvironment());

        Should.NotThrow(() => builder.ValidateRequiredConfiguration());
    }

    [Fact]
    public void ProductionConfiguration_WithTestOtpCodeInEnvironment_FailsWithConfigurationError()
    {
        var values = CompleteProductionEnvironment();
        values["Auth:TestOtpCode"] = "123456";
        var builder = BuildProductionBuilder(values);

        var ex = Should.Throw<InvalidOperationException>(() => builder.ValidateRequiredConfiguration());

        ex.Message.ShouldContain("Auth:TestOtpCode");
    }

    [Fact]
    public void ProductionConfiguration_WithoutAnyReverseProxyStance_FailsWithConfigurationError()
    {
        var values = CompleteProductionEnvironment();
        values.Remove("ReverseProxy:TrustedProxies:0");
        var builder = BuildProductionBuilder(values);

        var ex = Should.Throw<InvalidOperationException>(() => builder.ValidateRequiredConfiguration());

        ex.Message.ShouldContain("ReverseProxy:DirectlyExposed");
    }

    [Fact]
    public void ProductionConfiguration_WithDirectlyExposed_PassesValidation()
    {
        var values = CompleteProductionEnvironment();
        values.Remove("ReverseProxy:TrustedProxies:0");
        values["ReverseProxy:DirectlyExposed"] = "true";
        var builder = BuildProductionBuilder(values);

        Should.NotThrow(() => builder.ValidateRequiredConfiguration());
    }
}
