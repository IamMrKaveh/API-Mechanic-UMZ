using Application.Auth.Contracts;
using Application.Communication.Contracts;
using Application.Payment.Contracts;
using Application.Storage.Contracts;
using Infrastructure.Search.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using SharedKernel.Abstractions.Interfaces;
using System.Security.Cryptography;
using Tests.TestInfrastructure.Database;
using Tests.TestInfrastructure.Fakes;
using Tests.TestInfrastructure.Stubs;

namespace Tests.TestInfrastructure.Hosting;

public sealed class MechanicWebApplicationFactory(PostgresContainerFixture fixture)
    : WebApplicationFactory<Program>
{
    public MechanicWebApplicationFactory(
        PostgresContainerFixture fixture,
        IReadOnlyDictionary<string, string?> environmentOverrides)
        : this(fixture)
    {
        foreach (var (key, value) in environmentOverrides)
        {
            if (!_originalEnvironment.ContainsKey(key))
                _originalEnvironment[key] = Environment.GetEnvironmentVariable(key);
            Environment.SetEnvironmentVariable(key, value);
        }
    }

    private readonly Dictionary<string, string?> _originalEnvironment = CaptureAndSetTestEnvironment(fixture);
    private FakeElasticsearchServer? _elasticsearch;

    public FakeSmsSender FakeSms { get; } = new();

    public SettableDateTimeProvider Clock { get; } = new(TestClock.UtcNow);

    public FakeFileScanningService FileScanner { get; } = new();

    public FakeGoogleAuthenticationService Google { get; } = new();

    public FakePaymentGateway PaymentGateway { get; } = new("Zarinpal");

    public FakePaymentGateway PaymentGatewaySandbox { get; } = new("ZarinpalSandbox");

    public FakeElasticsearchServer Elasticsearch =>
        _elasticsearch ??= new FakeElasticsearchServer();

    private static Dictionary<string, string?> CaptureAndSetTestEnvironment(PostgresContainerFixture fixture)
    {
        LocalPostgresConnectionGuard.ThrowIfNotLocal(fixture.ConnectionString);

        var jwtKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
        var storagePath = Path.Combine(Path.GetTempPath(), "ledka-factory-storage");
        var values = new Dictionary<string, string?>
        {
            ["ASPNETCORE_ENVIRONMENT"] = "Testing",
            ["ConnectionStrings__DefaultConnection"] = fixture.ConnectionString,
            ["Jwt__Key"] = jwtKey,
            ["Auth__MaxOtpPerWindow"] = "1000",
            ["Auth__OtpIpRateLimitMaxAttempts"] = "1000",
            ["Auth__OtpPepper"] = "test-otp-pepper-value-123456",
            ["Auth__Cookie__RefreshTokenName"] = "refresh_token",
            ["RateLimitMiddleware__AuthenticatedMaxAttempts"] = "100000",
            ["RateLimitMiddleware__AnonymousMaxAttempts"] = "100000",
            ["RateLimitMiddleware__UnknownIpMaxAttempts"] = "100000",
            ["Cache__IsEnabled"] = "false",
            ["Storage__Provider"] = "Local",
            ["Storage__LocalBasePath"] = storagePath,
            ["Storage__BaseUrl"] = "https://localhost:44318/uploads",
            ["Storage__BucketName"] = "test-bucket",
            ["Storage__AccessKey"] = "test-access-key",
            ["Storage__SecretKey"] = "test-secret-key",
            ["Kavenegar__ApiKey"] = "test-api-key",
            ["ZarinPal__MerchantId"] = "00000000-0000-0000-0000-000000000001",
        };

        var originals = new Dictionary<string, string?>();
        foreach (var (key, value) in values)
        {
            originals[key] = Environment.GetEnvironmentVariable(key);
            Environment.SetEnvironmentVariable(key, value);
        }

        return originals;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureServices(services =>
        {
            services.AddTransient<IStartupFilter, LoopbackRemoteIpStartupFilter>();

            services.RemoveAll<IHostedService>();

            services.RemoveAll<ISmsService>();
            services.AddSingleton(FakeSms);
            services.AddSingleton<ISmsService>(sp => sp.GetRequiredService<FakeSmsSender>());

            services.RemoveAll<IDateTimeProvider>();
            services.AddSingleton<IDateTimeProvider>(Clock);

            services.RemoveAll<IFileScanningService>();
            services.AddSingleton<IFileScanningService>(FileScanner);

            services.RemoveAll<IGoogleAuthenticationService>();
            services.AddSingleton<IGoogleAuthenticationService>(Google);

            services.RemoveAll<IPaymentGateway>();
            services.AddScoped<IPaymentGateway>(_ => PaymentGateway);
            services.AddScoped<IPaymentGateway>(_ => PaymentGatewaySandbox);

            services.RemoveAll<IPaymentGatewayFactory>();
            services.AddScoped<IPaymentGatewayFactory, global::Infrastructure.Payment.Factory.PaymentGatewayFactory>();

            services.RemoveAll<ElasticsearchService>();
            services.AddScoped(sp => new ElasticsearchService(
                Elasticsearch.CreateClient(),
                sp.GetRequiredService<IAuditService>()));
        });
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _elasticsearch?.DisposeAsync().AsTask().GetAwaiter().GetResult();
            _elasticsearch = null;

            foreach (var (key, value) in _originalEnvironment)
            {
                Environment.SetEnvironmentVariable(key, value);
            }
        }

        base.Dispose(disposing);
    }
}
