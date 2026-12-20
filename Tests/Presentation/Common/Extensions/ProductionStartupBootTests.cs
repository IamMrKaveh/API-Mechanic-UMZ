using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Presentation.Common.Extensions;
using Tests.Security;

namespace Tests.Presentation.Common.Extensions;

public class ProductionStartupBootTests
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
        return values;
    }

    [Fact]
    public void ProductionStartup_WithoutHardeningEnvironmentValues_FailsWithConfigurationError()
    {
        var builder = BuildProductionBuilder(SecretEnvironment());

        var ex = Should.Throw<InvalidOperationException>(() => builder.ValidateRequiredConfiguration());

        ex.Message.ShouldContain("Auth:OtpPepper");
        ex.Message.ShouldContain("Zarinpal:AllowedIps");
    }

    [Fact]
    public void ProductionStartup_WithCompleteEnvironmentValues_Boots()
    {
        var builder = BuildProductionBuilder(CompleteProductionEnvironment());

        Should.NotThrow(() => builder.ValidateRequiredConfiguration());
    }

    [Fact]
    public void ProductionStartup_WithTestOtpCodeInEnvironment_FailsWithConfigurationError()
    {
        var values = CompleteProductionEnvironment();
        values["Auth:TestOtpCode"] = "123456";
        var builder = BuildProductionBuilder(values);

        var ex = Should.Throw<InvalidOperationException>(() => builder.ValidateRequiredConfiguration());

        ex.Message.ShouldContain("Auth:TestOtpCode");
    }
}
