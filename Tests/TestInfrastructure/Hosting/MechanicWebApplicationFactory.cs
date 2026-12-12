using Application.Auth.Contracts;
using Application.Communication.Contracts;
using Application.Storage.Contracts;
using Infrastructure.Search.Services;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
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
    private FakeElasticsearchServer? _elasticsearch;

    public FakeSmsSender FakeSms { get; } = new();

    public SettableDateTimeProvider Clock { get; } = new(DateTime.UtcNow);

    public FakeFileScanningService FileScanner { get; } = new();

    public FakeGoogleAuthenticationService Google { get; } = new();

    public FakeElasticsearchServer Elasticsearch =>
        _elasticsearch ??= new FakeElasticsearchServer();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        var jwtKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(48));
        var storagePath = Path.Combine(Path.GetTempPath(), "ledka-factory-storage");

        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = fixture.ConnectionString,
                ["Jwt:Key"] = jwtKey,
                ["Auth:TestOtpCode"] = "123456",
                ["Auth:MaxOtpPerWindow"] = "1000",
                ["Auth:OtpIpRateLimitMaxAttempts"] = "1000",
                ["RateLimitMiddleware:AuthenticatedMaxAttempts"] = "100000",
                ["RateLimitMiddleware:AnonymousMaxAttempts"] = "100000",
                ["RateLimitMiddleware:UnknownIpMaxAttempts"] = "100000",
                ["Cache:IsEnabled"] = "false",
                ["Storage:Provider"] = "Local",
                ["Storage:LocalBasePath"] = storagePath,
                ["Storage:BaseUrl"] = "https://localhost:44318/uploads",
            });
        });

        builder.ConfigureServices(services =>
        {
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
        }

        base.Dispose(disposing);
    }
}
