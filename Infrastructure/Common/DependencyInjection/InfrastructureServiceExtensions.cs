using Amazon.Runtime;
using Application.Assistant.Contracts;
using Application.Attribute.Adapters;
using Application.Auth.Contracts;
using Application.Auth.Features.Shared;
using Application.Brand.Adapters;
using Application.Cart.Options;
using Application.Common.Options;
using Application.Discount.Contracts;
using Application.Localization.Contracts;
using Application.Location.Contracts;
using Application.GiftCard.Options;
using Application.GiftCard.Services;
using Application.Tax.Contracts;
using Domain.Tax.Interfaces;
using Infrastructure.Tax.Services;
using Application.Notification.Contracts;
using Application.Passkey.Contracts;
using Application.Passkey.Options;
using Application.Push.Contracts;
using Application.Push.Options;
using Infrastructure.Passkey.Services;
using Infrastructure.Push.Services;
using Application.Referral.Contracts;
using Application.Referral.Options;
using Application.Referral.Services;
using Application.Payment.Contracts;
using Application.Pricing.Contracts;
using Application.Risk.Contracts;
using Application.Storage.Contracts;
using Domain.Attribute.Interfaces;
using Domain.Brand.Interfaces;
using Domain.Payment.Interfaces;
using Domain.Review.Interfaces;
using Domain.Wallet.FraudDetection;
using Domain.Wallet.FraudDetection.Rules;
using Infrastructure.Assistant.Clients;
using Infrastructure.Assistant.Indexing;
using Infrastructure.Audit.Services;
using Infrastructure.Audit.Storage;
using Infrastructure.Auth.Options;
using Infrastructure.Auth.Services;
using Infrastructure.BackgroundJobs;
using Infrastructure.BackgroundJobs.Options;
using Infrastructure.BackgroundJobs.Services;
using Infrastructure.Cache;
using Infrastructure.Cache.Health;
using Infrastructure.Cache.Redis.Lock;
using Infrastructure.Cache.Redis.Services;
using Infrastructure.Cache.Services;
using Infrastructure.Common.DependencyInjection;
using Infrastructure.Common.Options;
using Infrastructure.Common.Services;
using Infrastructure.Communication.HealthChecks;
using Infrastructure.Communication.Options;
using Infrastructure.Communication.Services;
using Infrastructure.DataProtection.Repositories;
using Infrastructure.Discount.Services;
using Infrastructure.Inventory.Services;
using Infrastructure.Localization.Services;
using Infrastructure.Location.Services;
using Infrastructure.Media.Services;
using Infrastructure.Notification.Services;
using Infrastructure.Order.Seeders;
using Infrastructure.Payment.Factory;
using Infrastructure.Payment.Repositories;
using Infrastructure.Payment.Seeders;
using Infrastructure.Payment.Services;
using Infrastructure.Payment.ZarinPal;
using Infrastructure.Payment.ZarinPal.HealthChecks;
using Application.Payment.Options;
using Infrastructure.Persistence;
using Infrastructure.Persistence.Interceptors;
using Infrastructure.Persistence.Outbox;
using Infrastructure.Pricing.QueryServices;
using Infrastructure.Product.QueryServices;
using Infrastructure.Risk.QueryServices;
using Domain.Risk.Rules;
using Infrastructure.Product.Repositories;
using Infrastructure.Review.Services;
using Infrastructure.Search;
using Infrastructure.Search.Contracts;
using Infrastructure.Search.HealthChecks;
using Infrastructure.Search.Options;
using Infrastructure.Search.Services;
using Infrastructure.Security.Services;
using Infrastructure.Storage.Options;
using Infrastructure.Storage.Services;
using Scrutor;
using DateTimeProvider = Infrastructure.Common.Services.DateTimeProvider;
using HealthStatus = Microsoft.Extensions.Diagnostics.HealthChecks.HealthStatus;
using IAuditArchiveStorage = Domain.Audit.Interfaces.IAuditArchiveStorage;
using IConfiguration = Microsoft.Extensions.Configuration.IConfiguration;

namespace Infrastructure.Common.DependencyInjection;

public static class InfrastructureServiceExtensions
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddPersistence(configuration);
        services.AddCaching(configuration);
        services.AddInfrastructureCoreServices();
        services.AddRepositories();
        services.AddQueryServices();
        services.AddDomainServices();
        services.AddAuthServices();
        services.AddPaymentServices(configuration);
        services.AddStorageServices(configuration);
        services.AddCommunicationServices(configuration);
        services.AddSearchServices(configuration);
        services.AddAssistantServices();
        services.AddBackgroundServices(configuration);
        services.AddHealthChecks(configuration);
        services.AddDataProtectionLayer(configuration);
        services.AddJwtAuthentication();
        services.AddLocalizationServices();
        services.AddCacheEncryption(configuration);
        services.AddInfrastructureMediatRHandlers();

        return services;
    }

    /// <summary>
    /// MediatR is configured once, in the Application layer, and only scans the
    /// Application assembly. Notification handlers that live in Infrastructure
    /// (payment notifications, search index synchronisation) therefore have to be
    /// registered explicitly, otherwise they are never invoked.
    /// </summary>
    private static void AddInfrastructureMediatRHandlers(this IServiceCollection services)
    {
        var handlerInterface = typeof(INotificationHandler<>);
        var assembly = typeof(InfrastructureServiceExtensions).Assembly;

        foreach (var type in assembly.GetTypes())
        {
            if (type.IsAbstract || type.IsInterface)
                continue;

            if (!handlerInterface.IsAssignableFrom(type))
                continue;

            services.AddTransient(type);

            foreach (var @interface in type.GetInterfaces()
                .Where(i => i.IsGenericType && i.GetGenericTypeDefinition() == handlerInterface))
            {
                services.AddTransient(@interface, type);
            }
        }
    }

    private static void AddCaching(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<CacheOptions>()
            .Bind(configuration.GetSection(CacheOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        var cacheOptions = configuration.GetSection(CacheOptions.SectionName).Get<CacheOptions>()
            ?? new CacheOptions();

        // An empty connection string counts as "not configured": the shipped
        // appsettings.json declares "Redis": "" so the null-coalescing chain would
        // never fall through to the configured fallback.
        var redisConnectionString = FirstNonEmpty(
            configuration.GetConnectionString("Redis"),
            configuration["Cache:RedisConnectionString"],
            "localhost:6379");

        services.AddMediatRResponseCache(configuration, cacheOptions, redisConnectionString);

        if (cacheOptions.UseRedis)
        {
            services.AddSingleton<IConnectionMultiplexer>(_ =>
                ConnectionMultiplexer.Connect(redisConnectionString));

            services.AddStackExchangeRedisCache(options =>
            {
                options.Configuration = redisConnectionString;
                options.InstanceName = cacheOptions.KeyPrefix;
            });

            services.AddScoped<RedisCacheService>();
            services.AddScoped<ICacheService>(sp =>
            {
                var inner = sp.GetRequiredService<RedisCacheService>();
                var encryptionOptions = sp.GetRequiredService<IOptions<CacheEncryptionOptions>>();
                if (!encryptionOptions.Value.IsEnabled)
                    return inner;

                var logger = sp.GetRequiredService<ILogger<EncryptedRedisCacheService>>();
                return new EncryptedRedisCacheService(inner, encryptionOptions, logger);
            });

            // Scoped: the lock audits its release through the scoped IAuditService.
            services.AddScoped<IDistributedLock, DistributedLockService>();
            services.AddScoped<RateLimitService>();
            services.AddScoped<InMemoryRateLimitService>();
            services.AddScoped<ResilientRateLimitService>();
            services.AddScoped<IRateLimitService>(sp =>
                sp.GetRequiredService<ResilientRateLimitService>());
            services.AddScoped<IIdempotencyService, RedisIdempotencyService>();
        }
        else
        {
            services.AddMemoryCache();
            services.AddDistributedMemoryCache();
            services.AddScoped<ICacheService, InMemoryCacheService>();
            services.AddScoped<IDistributedLock, NoOpDistributedLock>();
            services.AddScoped<IRateLimitService, InMemoryRateLimitService>();
            services.AddScoped<IIdempotencyService, CacheIdempotencyService>();
        }

    }

    private static void AddCacheEncryption(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<CacheEncryptionOptions>()
            .Bind(configuration.GetSection(CacheEncryptionOptions.SectionName));
    }

    private static string FirstNonEmpty(params string?[] candidates)
    {
        foreach (var candidate in candidates)
        {
            if (!string.IsNullOrWhiteSpace(candidate))
                return candidate;
        }

        return string.Empty;
    }

    private static void AddLocalizationServices(this IServiceCollection services)
    {
        services.AddSingleton<ILocalizedErrorMessageProvider,
            LocalizedErrorMessageProvider>();
    }

    private static void AddPersistence(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddSingleton<AuditableEntityInterceptor>();
        services.AddSingleton<DomainEventInterceptor>();

        var environment = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT");
        var isDevelopment = string.Equals(
            environment,
            Environments.Development,
            StringComparison.OrdinalIgnoreCase);

        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("DefaultConnection connection string was not found.");

        services.AddDbContext<DBContext>((sp, options) =>
        {
            options.UseNpgsql(
                connectionString,
                npgsql =>
                {
                    npgsql.MigrationsAssembly(typeof(DBContext).Assembly.FullName);
                    npgsql.UseQuerySplittingBehavior(QuerySplittingBehavior.SingleQuery);

                    if (!isDevelopment)
                    {
                        npgsql.EnableRetryOnFailure(
                            maxRetryCount: 3,
                            maxRetryDelay: TimeSpan.FromSeconds(5),
                            errorCodesToAdd: null);
                    }
                });

            // Interceptors are added once inside DBContext.OnConfiguring via constructor
            // injection; adding them here as well would run every interceptor twice.
            options.UseResponseCacheAutoEvict(sp);
        });

        services.AddScoped<IPostCommitActions, PostCommitActions>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IDatabaseConstraintClassifier, PostgresDatabaseConstraintClassifier>();
        services.AddSingleton<ISqlConnectionFactory, SqlConnectionFactory>();
        services.AddScoped<IOutboxProcessor, OutboxProcessor>();
    }

    private static void AddRepositories(this IServiceCollection services)
    {
        services.Scan(scan => scan
            .FromAssemblyOf<ProductRepository>()
            .AddClasses(classes => classes
                .Where(type =>
                    type.Name.EndsWith("Repository", StringComparison.Ordinal) &&
                    type != typeof(PaymentRepository)))
                .UsingRegistrationStrategy(RegistrationStrategy.Skip)
                .AsMatchingInterface()
                .WithScopedLifetime());

        services.AddScoped<IAttributeTypeUniquenessChecker, AttributeTypeUniquenessCheckerAdapter>();
        services.AddScoped<IPaymentTransactionRepository, PaymentRepository>();
    }

    private static void AddQueryServices(this IServiceCollection services)
    {
        services.Scan(scan => scan
            .FromAssemblyOf<ProductQueryService>()
            .AddClasses(classes => classes
                .Where(type => type.Name.EndsWith("QueryService", StringComparison.Ordinal)))
                .UsingRegistrationStrategy(RegistrationStrategy.Skip)
                .AsMatchingInterface()
                .WithScopedLifetime());

        services.AddScoped<IPriceSignalReader, PriceSignalReader>();
        services.AddScoped<IRiskSignalReader, RiskSignalReader>();
    }

    private static void AddDomainServices(this IServiceCollection services)
    {
        services.AddScoped<IAuditMaskingService, AuditMaskingService>();
        services.AddScoped<IAuditService, AuditService>();

        services.AddScoped<IBrandUniquenessChecker, BrandUniquenessCheckerAdapter>();
        services.AddScoped<IDiscountService, DiscountService>();
        services.AddScoped<IFraudDetectionRule, HighVelocityRule>();
        services.AddScoped<IFraudDetectionRule, UnusualAmountRule>();
        services.AddScoped<IFraudDetectionRule, RapidTopUpWithdrawRule>();
        services.AddScoped<IFraudDetectionRule, MultipleFailedTopUpRule>();
        services.AddScoped<IOrderRiskRule, NewAccountHighValueRule>();
        services.AddScoped<IOrderRiskRule, OrderVelocityRule>();
        services.AddScoped<IOrderRiskRule, PaymentFailureRule>();
        services.AddScoped<IOrderRiskRule, AddressChangeRule>();
        services.AddScoped<IOrderRiskRule, SharedIpRule>();
        services.AddScoped<IOrderRiskRule, UnusualOrderAmountRule>();
        services.AddScoped<IOrderRiskRule, MissingUserAgentRule>();
        services.AddScoped<IInventoryService, InventoryService>();
        services.AddScoped<INotificationService, NotificationService>();
        services.AddScoped<IReferralService, ReferralService>();
        services.AddScoped<GiftCardCodeService>();
        services.AddScoped<IWebPushSender, WebPushSender>();
        services.AddScoped<IPurchaseVerificationService, PurchaseVerificationService>();
        services.AddScoped<IPasskeyService, Fido2PasskeyService>();
        services.AddScoped<IPasskeyChallengeStore, PasskeyChallengeStore>();
        services.AddScoped<IProductTaxCategoryReader, ProductTaxCategoryReader>();
        services.AddScoped<ITaxAuthorityClient, ManualTaxAuthorityClient>();
    }

    private static void AddAuthServices(this IServiceCollection services)
    {
        services.AddOptions<InitialAdminOptions>()
            .BindConfiguration(IInitialAdminOptions.SectionName)
            .ValidateOnStart();

        services.AddSingleton<IInitialAdminOptions>(sp =>
            sp.GetRequiredService<IOptions<InitialAdminOptions>>().Value);

        services.AddScoped<IPasswordHasher, PasswordHasher>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<ISessionService, SessionService>();
        services.AddScoped<ISessionRevocationChecker, SessionRevocationChecker>();
        services.AddScoped<IOtpService, OtpService>();
        services.AddScoped<IJwtTokenGenerator, JwtTokenGenerator>();

        services.AddOptions<PasskeyOptions>()
            .BindConfiguration(PasskeyOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();
    }

    private static void AddStorageServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddScoped<IMediaService, MediaService>();

        var storageSection = configuration.GetSection(StorageOptions.SectionName);

        services.AddOptions<StorageOptions>()
            .Bind(storageSection)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<AntivirusOptions>()
            .Bind(configuration.GetSection(AntivirusOptions.SectionName));

        services.AddSingleton<IFileMagicBytesValidator, FileMagicBytesValidator>();

        var antivirusOptions = configuration.GetSection(AntivirusOptions.SectionName).Get<AntivirusOptions>()
            ?? new AntivirusOptions();

        if (antivirusOptions.IsEnabled)
            services.AddScoped<IFileScanningService, ClamAvFileScanningService>();
        else
            services.AddSingleton<IFileScanningService, NullFileScanningService>();

        var storageOptions = storageSection.Get<StorageOptions>()
            ?? throw new InvalidOperationException(
                $"Storage configuration section '{StorageOptions.SectionName}' is missing.");

        if (string.IsNullOrWhiteSpace(storageOptions.Provider))
            throw new InvalidOperationException("Storage provider is not configured.");

        if (string.IsNullOrWhiteSpace(storageOptions.BucketName))
            throw new InvalidOperationException("Storage bucket name is not configured.");

        var provider = storageOptions.Provider.Trim().ToLowerInvariant();

        switch (provider)
        {
            case "s3":
            case "aws":
            case "arvan":
            case "liara":
            case "minio":
                services.AddSingleton<IAmazonS3>(sp =>
                {
                    var opts = sp.GetRequiredService<IOptions<StorageOptions>>().Value;

                    var config = new AmazonS3Config
                    {
                        ServiceURL = opts.Endpoint,
                        ForcePathStyle = opts.ForcePathStyle,
                        AuthenticationRegion = opts.Region,
                        UseHttp = opts.UseHttp,
                        RequestChecksumCalculation = RequestChecksumCalculation.WHEN_REQUIRED,
                        ResponseChecksumValidation = ResponseChecksumValidation.WHEN_REQUIRED
                    };

                    return new AmazonS3Client(opts.AccessKey, opts.SecretKey, config);
                });

                services.AddScoped<IStorageService, S3FileStorageService>();
                break;

            case "local":
                services.AddScoped<IStorageService, LocalFileStorageService>();
                break;

            default:
                throw new NotSupportedException(
                    $"Storage provider '{storageOptions.Provider}' is not supported. " +
                    $"Supported providers: S3, AWS, Arvan, Liara, MinIO, Local.");
        }
    }

    private static void AddCommunicationServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddHttpClient<ILocationService, LocationService>(client =>
        {
            client.BaseAddress = new Uri("https://iran-locations-api.ir/api/v1/fa/");
            client.Timeout = TimeSpan.FromSeconds(15);
        })
        .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler
        {
            AllowAutoRedirect = true,
            MaxAutomaticRedirections = 5
        });

        services.AddOptions<KavenegarOptions>()
            .Bind(configuration.GetSection(KavenegarOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddHttpClient<ISmsService, SmsService>(client =>
        {
            client.Timeout = TimeSpan.FromSeconds(10);
        })
            .AddTransientHttpErrorPolicy(policy =>
                policy.WaitAndRetryAsync(3, retryAttempt =>
                    TimeSpan.FromSeconds(Math.Pow(2, retryAttempt))))
            .AddTransientHttpErrorPolicy(policy =>
                policy.CircuitBreakerAsync(5, TimeSpan.FromSeconds(30)));

        services.AddOptions<SmtpOptions>()
            .Bind(configuration.GetSection(SmtpOptions.SectionName));

        services.AddScoped<IEmailService, SmtpEmailService>();
    }

    private static IServiceCollection AddPaymentServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<ZarinPalOptions>()
            .Bind(configuration.GetSection(ZarinPalOptions.SectionName))
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<FrontendUrlsOptions>()
            .Bind(configuration.GetSection(FrontendUrlsOptions.SectionName))
            .ValidateOnStart();

        services.AddOptions<ApiBaseUrlOptions>()
            .Bind(configuration.GetSection(ApiBaseUrlOptions.SectionName))
            .ValidateOnStart();

        services.AddScoped<IPaymentGatewayFactory, PaymentGatewayFactory>();
        services.AddScoped<IPaymentService, PaymentService>();
        services.AddScoped<IPaymentCallbackNonceService, PaymentCallbackNonceService>();

        services.AddHttpClient<ZarinPalPaymentGateway>((sp, client) =>
        {
            var opts = sp.GetRequiredService<IOptions<ZarinPalOptions>>().Value;
            var baseUrl = string.IsNullOrWhiteSpace(opts.ApiBaseUrl)
                ? "https://api.zarinpal.com/pg/v4/payment/"
                : opts.ApiBaseUrl;
            if (!baseUrl.EndsWith('/')) baseUrl += "/";
            client.BaseAddress = new Uri(baseUrl, UriKind.Absolute);
            client.Timeout = TimeSpan.FromSeconds(opts.TimeoutSeconds > 0 ? opts.TimeoutSeconds : 30);
        })
        .AddTransientHttpErrorPolicy(p => p.WaitAndRetryAsync(2, i => TimeSpan.FromSeconds(i)))
        .AddTransientHttpErrorPolicy(p => p.CircuitBreakerAsync(5, TimeSpan.FromSeconds(60)));

        services.AddHttpClient("ZarinPalSandbox", (sp, client) =>
        {
            var opts = sp.GetRequiredService<IOptions<ZarinPalOptions>>().Value;
            var baseUrl = string.IsNullOrWhiteSpace(opts.SandboxApiBaseUrl)
                ? "https://sandbox.zarinpal.com/"
                : opts.SandboxApiBaseUrl;
            if (!baseUrl.EndsWith('/')) baseUrl += "/";
            client.BaseAddress = new Uri(baseUrl, UriKind.Absolute);
            client.Timeout = TimeSpan.FromSeconds(opts.TimeoutSeconds > 0 ? opts.TimeoutSeconds : 30);
        })
        .AddTransientHttpErrorPolicy(p => p.WaitAndRetryAsync(2, i => TimeSpan.FromSeconds(i)));

        services.AddScoped<ZarinPalPaymentGateway>();
        services.AddScoped<ZarinPalSandboxGateway>();

        services.AddScoped<IPaymentGateway>(sp => sp.GetRequiredService<ZarinPalPaymentGateway>());
        services.AddScoped<IPaymentGateway>(sp => sp.GetRequiredService<ZarinPalSandboxGateway>());

        return services;
    }

    private static void AddSearchServices(this IServiceCollection services, IConfiguration configuration)
    {
        var elasticsearchSection = configuration.GetSection(ElasticsearchOptions.SectionName);

        services.AddOptions<ElasticsearchOptions>()
            .Bind(elasticsearchSection)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<ElasticsearchMetricsOptions>()
            .Bind(elasticsearchSection.GetSection("Metrics"));

        var options = elasticsearchSection.Get<ElasticsearchOptions>();

            services.AddSingleton<ElasticsearchMetrics>();
            services.AddScoped<ElasticsearchCircuitBreaker>();
            services.AddScoped<IElasticDeadLetterQueue, ElasticDeadLetterQueue>();


        if (options is not null && options.IsEnabled)
        {
            services.AddSingleton<ElasticsearchClient>(sp =>
                ElasticClientFactory.Create(sp.GetRequiredService<IOptions<ElasticsearchOptions>>()));

            services.AddScoped<ElasticsearchService>();
            services.AddScoped<IElasticsearchIndexer, ElasticsearchIndexer>();
            services.AddScoped<ISearchService, ResilientElasticSearchService>();
            services.AddScoped<IElasticIndexManager, ElasticIndexManager>();
            services.AddScoped<IElasticBulkService, ElasticBulkService>();
            services.AddScoped<ISearchStatsService, ElasticsearchStatsService>();
            services.AddScoped<ISearchDatabaseSyncService, ElasticsearchDatabaseSyncService>();
            services.AddScoped<IAssistantIndex, ElasticsearchAssistantIndex>();
        }
        else
        {
            services.AddScoped<IElasticsearchIndexer, NoOpElasticsearchIndexer>();
            services.AddScoped<ISearchService, NoOpSearchService>();
            services.AddScoped<IElasticIndexManager, NoOpElasticIndexManager>();
            services.AddScoped<IElasticBulkService, NoOpElasticBulkService>();
            services.AddScoped<ISearchStatsService, NoOpSearchStatsService>();
            services.AddScoped<ISearchDatabaseSyncService, NoOpSearchDatabaseSyncService>();
            services.AddScoped<IAssistantIndex, NullAssistantIndex>();
        }
    }

    private static void AddAssistantServices(this IServiceCollection services)
    {
        services.AddHttpClient<IChatModelClient, OpenAiChatModelClient>(client =>
            client.Timeout = Timeout.InfiniteTimeSpan);
        services.AddHttpClient<IEmbeddingService, OpenAiEmbeddingService>(client =>
            client.Timeout = Timeout.InfiniteTimeSpan);
    }

    private static void AddBackgroundServices(this IServiceCollection services, IConfiguration configuration)
    {
        var archiveProvider = configuration["Storage:AuditArchive:Provider"];

        if (string.Equals(archiveProvider, "S3", StringComparison.OrdinalIgnoreCase))
        {
            services.AddScoped<IAuditArchiveStorage, S3AuditArchiveStorage>();
        }
        else
        {
            services.AddScoped<IAuditArchiveStorage, FileSystemAuditArchiveStorage>();
        }

        services.AddHostedService<AbandonedCartRecoveryJob>();
        services.AddHostedService<ExpireGiftCardsJob>();
        services.AddHostedService<CampaignWindowJob>();
        services.AddHostedService<LoyaltyMaintenanceJob>();
        services.AddHostedService<RiskAssessmentJob>();
        services.AddHostedService<AssistantRetentionJob>();
        services.AddHostedService<AuditRetentionJob>();
        services.AddHostedService<AuditHashUpgradeJob>();
        services.AddHostedService<ExpiredOrderCleanupJob>();
        services.AddHostedService<ExpiredSessionCleanupJob>();
        services.AddHostedService<FraudDetectionJob>();
        services.AddHostedService<InventoryReservationExpiryJob>();
        services.AddHostedService<OrderStatusSeeder>();
        services.AddHostedService<OrphanedFileCleanupJob>();
        services.AddHostedService<OutboxArchiveJob>();
        services.AddHostedService<OutboxProcessingJob>();
        services.AddHostedService<PaymentCleanupJob>();
        services.AddHostedService<PaymentMethodSeeder>();
        services.AddHostedService<PaymentReconciliationJob>();
        services.AddHostedService<WalletReconciliationJob>();
        services.AddHostedService<WalletDebitRequestExpiryJob>();
        services.AddHostedService<WalletReservationExpiryJob>();
        services.AddHostedService<WalletTopUpCleanupJob>();

        var elasticsearchSection = configuration.GetSection(ElasticsearchOptions.SectionName);
        var options = elasticsearchSection.Get<ElasticsearchOptions>();

        if (options is not null && options.IsEnabled)
        {
            services.AddHostedService<ElasticsearchOutboxJob>();

            if (options.EnableBackgroundSync)
                services.AddHostedService<ElasticsearchSyncJob>();
        }

        services.AddOptions<ReservationExpiryOptions>()
            .BindConfiguration(ReservationExpiryOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<WalletDebitRequestExpiryOptions>()
            .BindConfiguration(WalletDebitRequestExpiryOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<CartRecoveryOptions>()
            .BindConfiguration(CartRecoveryOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<ReferralOptions>()
            .BindConfiguration(ReferralOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<GiftCardOptions>()
            .BindConfiguration(GiftCardOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();

        services.AddOptions<VapidOptions>()
            .BindConfiguration(VapidOptions.SectionName);
    }

    private static void AddHealthChecks(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection")!;

        var cacheOptions = configuration.GetSection(CacheOptions.SectionName).Get<CacheOptions>()
            ?? new CacheOptions();

        var elasticsearchOptions = configuration.GetSection(ElasticsearchOptions.SectionName).Get<ElasticsearchOptions>()
            ?? new ElasticsearchOptions();

        var builder = services.AddHealthChecks()
            .AddNpgSql(
                connectionString,
                name: "postgresql",
                tags: new[] { "db", "sql", "postgresql", "ready", "critical" });

        if (cacheOptions.UseRedis)
        {
            builder.AddCheck<RedisCacheHealthCheck>(
                name: "redis",
                tags: new[] { "cache", "redis", "ready" });
        }

        if (elasticsearchOptions.IsEnabled)
        {
            builder.AddCheck<ElasticsearchHealthCheck>(
                name: "elasticsearch",
                tags: new[] { "search", "elasticsearch", "ready" });

            builder.AddCheck<ElasticsearchIndexHealthCheck>(
                name: "elasticsearch-index",
                tags: new[] { "search", "elasticsearch" });

            builder.AddCheck<ElasticsearchDLQHealthCheck>(
                name: "elasticsearch-dlq",
                tags: new[] { "search", "elasticsearch" });
        }

        builder.AddCheck<KavenegarHealthCheck>(
            name: "kavenegar",
            failureStatus: HealthStatus.Degraded,
            tags: new[] { "sms", "external" });

        builder.AddCheck<ZarinPalHealthCheck>(
            name: "zarinpal",
            failureStatus: HealthStatus.Degraded,
            tags: new[] { "payment", "external" });

        services.AddMemoryCache();
    }

    private static void AddDataProtectionLayer(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        var cacheOptions = configuration.GetSection(CacheOptions.SectionName).Get<CacheOptions>()
            ?? new CacheOptions();

        if (!cacheOptions.UseRedis)
        {
            services.AddDataProtection();
            return;
        }

        services.AddDataProtection().Services.AddSingleton<IXmlRepository>(provider =>
            new ResilientRedisXmlRepository(
                provider.GetRequiredService<IConnectionMultiplexer>(),
                provider.GetRequiredService<ILogger<ResilientRedisXmlRepository>>(),
                "DataProtection",
                TimeSpan.FromDays(90)));
    }

    private static void AddInfrastructureCoreServices(this IServiceCollection services)
    {
        services.AddScoped<IDomainEventDispatcher, DomainEventDispatcher>();
        services.AddScoped<IUrlResolverService, UrlResolverService>();
        services.AddSingleton<SharedContracts.Diagnostics.BusinessMetrics>();
        services.AddSingleton<IDateTimeProvider, DateTimeProvider>();
        services.AddSingleton<IOutboxEventTypeRegistry,
            OutboxEventTypeRegistry>();
    }

    private static void AddJwtAuthentication(this IServiceCollection services)
    {
        services.AddOptions<JwtOptions>()
            .BindConfiguration(JwtOptions.SectionName)
            .ValidateDataAnnotations()
            .ValidateOnStart();
    }

    private sealed class NpgsqlHealthCheck(string connectionString) : IHealthCheck
    {
        public async Task<HealthCheckResult> CheckHealthAsync(
            HealthCheckContext context,
            CancellationToken cancellationToken = default)
        {
            try
            {
                await using var connection = new NpgsqlConnection(connectionString);
                await connection.OpenAsync(cancellationToken);
                await using var command = connection.CreateCommand();
                command.CommandText = "SELECT 1";
                await command.ExecuteScalarAsync(cancellationToken);
                return HealthCheckResult.Healthy();
            }
            catch (Exception ex)
            {
                return HealthCheckResult.Unhealthy(ex.Message);
            }
        }
    }
}
