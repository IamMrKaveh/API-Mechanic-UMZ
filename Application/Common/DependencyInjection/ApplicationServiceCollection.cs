using Application.Assistant.Contracts;
using Application.Assistant.Options;
using Application.Assistant.Services;
using Application.Auth.Features.Shared;
using Application.Common.Services;
using Application.Campaign.Contracts;
using Application.Campaign.Services;
using Application.Experiment.Contracts;
using Application.Experiment.Services;
using Application.Order.Features.Commands.CheckoutFromCart.Interfaces;
using Application.Order.Features.Commands.CheckoutFromCart.Services;
using Application.Order.Features.Commands.CheckoutFromCart.Services.Strategies;
using Application.Payment.Adapters;
using Application.Loyalty.Contracts;
using Application.Purchase.Options;
using Application.Pricing.Options;
using Application.Risk.Contracts;
using Application.Risk.Options;
using Application.Risk.Services;
using Application.Loyalty.Options;
using Application.Loyalty.Services;
using Application.Tax.Contracts;
using Application.Tax.Options;
using Application.Tax.Services;
using Domain.Inventory.Services;
using Microsoft.Extensions.Configuration;
using Domain.Media.Services;
using Domain.Payment.Services;
using Domain.Review.Services;
using Domain.Shipping.Services;
using Domain.Support.Services;

namespace Application.Common.DependencyInjection;

public static class ApplicationServiceCollection
{
    public static IServiceCollection AddApplicationServices(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // Bind Auth settings (OTP window, lockout policy, OTP pepper, session
        // lifetime) to the "Auth" section so consumers see configured values
        // instead of code defaults.
        services.Configure<AuthOptions>(configuration.GetSection(AuthOptions.SectionName));

        services.RegisterMediatR(configuration);
        services.RegisterDomainServices();
        services.RegisterApplicationServices();
        services.RegisterCheckoutServices();
        services.RegisterValidators();
        services.AddApplicationMappings();
        return services;
    }

    private static IServiceCollection RegisterMediatR(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddMediatR(cfg =>
        {
            // MediatR 14 requires a license key outside development/testing
            // (without one it logs a warning at startup). Supply it via the
            // "MediatR:LicenseKey" setting (env var MediatR__LicenseKey);
            // when unset the development behavior is unchanged.
            var licenseKey = configuration.GetValue<string>("MediatR:LicenseKey");
            if (!string.IsNullOrWhiteSpace(licenseKey))
            {
                cfg.LicenseKey = licenseKey;
            }

            cfg.RegisterServicesFromAssembly(typeof(ApplicationServiceCollection).Assembly);

            cfg.AddBehavior(typeof(IPipelineBehavior<,>), typeof(UnhandledExceptionLoggingBehavior<,>));
            cfg.AddBehavior(typeof(IPipelineBehavior<,>), typeof(LoggingBehavior<,>));
            cfg.AddBehavior(typeof(IPipelineBehavior<,>), typeof(QueryLoggingBehavior<,>));
            cfg.AddBehavior(typeof(IPipelineBehavior<,>), typeof(ValidationBehavior<,>));
            cfg.AddBehavior(typeof(IPipelineBehavior<,>), typeof(DomainExceptionBehavior<,>));

            cfg.AddBehavior(typeof(IPipelineBehavior<,>), typeof(IdempotencyBehavior<,>));
            cfg.AddBehavior(typeof(IPipelineBehavior<,>), typeof(PaginationBehavior<,>));
            cfg.AddBehavior(typeof(IPipelineBehavior<,>), typeof(TransactionBehavior<,>));
            cfg.AddBehavior(typeof(IPipelineBehavior<,>), typeof(AuditingBehavior<,>));
        });

        return services;
    }

    private static IServiceCollection RegisterDomainServices(this IServiceCollection services)
    {
        services.AddScoped<ShippingDomainService>();
        services.AddScoped<ReviewDomainService>();
        services.AddScoped<InventoryDomainService>();
        services.AddScoped<PaymentDomainService>();
        services.AddScoped<MediaDomainService>();
        services.AddScoped<TicketDomainService>();

        return services;
    }

    private static IServiceCollection RegisterApplicationServices(this IServiceCollection services)
    {
        services.AddScoped<IAuditContextEnricher, AuditContextEnricher>();
        services.AddScoped<PaymentSettlementService>();
        services.AddScoped<IPaymentInitiator, PaymentInitiator>();
        services.AddScoped<IExperimentAssignmentService, ExperimentAssignmentService>();
        services.AddScoped<IEffectivePriceResolver, EffectivePriceResolver>();
        services.AddScoped<ICampaignQuotaService, CampaignQuotaService>();
        services.AddScoped<ITaxResolutionService, TaxResolutionService>();
        services.AddScoped<ILoyaltyService, LoyaltyService>();
        services.AddScoped<IOrderRiskService, OrderRiskService>();
        services.AddScoped<IAssistantChatService, AssistantChatService>();
        services.AddScoped<IAssistantRetriever, AssistantRetriever>();

        services.AddOptions<AssistantOptions>()
            .BindConfiguration(AssistantOptions.SectionName)
            .ValidateOnStart();

        services.AddOptions<RiskScoringOptions>()
            .BindConfiguration(RiskScoringOptions.SectionName)
            .ValidateOnStart();

        services.AddOptions<LoyaltyOptions>()
            .BindConfiguration(LoyaltyOptions.SectionName)
            .ValidateOnStart();

        services.AddOptions<PurchasePlanningOptions>()
            .BindConfiguration(PurchasePlanningOptions.SectionName)
            .ValidateOnStart();

        services.AddOptions<DynamicPricingOptions>()
            .BindConfiguration(DynamicPricingOptions.SectionName)
            .ValidateOnStart();
        services.AddScoped<IInvoiceIssuingService, InvoiceIssuingService>();

        services.AddOptions<TaxOptions>()
            .BindConfiguration(TaxOptions.SectionName)
            .ValidateOnStart();

        return services;
    }

    // Checkout orchestration is application logic (it coordinates repositories,
    // domain services and payment strategies), so its implementations live in
    // Application next to their interfaces instead of in Infrastructure.
    private static IServiceCollection RegisterCheckoutServices(this IServiceCollection services)
    {
        services.AddScoped<ICheckoutOrchestrationService, CheckoutOrchestrationService>();
        services.AddScoped<ICheckoutAddressResolverService, CheckoutAddressResolverService>();
        services.AddScoped<ICheckoutCartItemBuilderService, CheckoutCartItemBuilderService>();
        services.AddScoped<ICheckoutDiscountApplicatorService, CheckoutDiscountApplicatorService>();
        services.AddScoped<ICheckoutOrderCreationService, CheckoutOrderCreationService>();
        services.AddScoped<ICheckoutPaymentProcessorService, CheckoutPaymentProcessorService>();
        services.AddScoped<ICheckoutPaymentStrategy, CashOnDeliveryCheckoutPaymentStrategy>();
        services.AddScoped<ICheckoutPaymentStrategy, WalletCheckoutPaymentStrategy>();
        services.AddScoped<ICheckoutPaymentStrategy, ZarinPalCheckoutPaymentStrategy>();
        services.AddScoped<ICheckoutPaymentStrategyResolver, CheckoutPaymentStrategyResolver>();
        services.AddScoped<ICheckoutPriceValidatorService, CheckoutPriceValidatorService>();
        services.AddScoped<ICheckoutShippingValidatorService, CheckoutShippingValidatorService>();
        services.AddScoped<ICheckoutStockValidatorService, CheckoutStockValidatorService>();

        return services;
    }

    private static IServiceCollection RegisterValidators(this IServiceCollection services)
    {
        services.AddValidatorsFromAssembly(typeof(ApplicationServiceCollection).Assembly);

        return services;
    }
}
