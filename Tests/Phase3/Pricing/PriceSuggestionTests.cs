using Application.Pricing.Features.Commands.AcceptPriceSuggestion;
using Application.Pricing.Features.Commands.RefreshPriceSuggestions;
using Application.Pricing.Features.Commands.RejectPriceSuggestion;
using Application.Pricing.Options;
using Domain.Campaign.Enums;
using Domain.Campaign.Interfaces;
using Domain.Pricing.Aggregates;
using Domain.Pricing.Enums;
using Domain.Pricing.Interfaces;
using Domain.Pricing.ValueObjects;
using Domain.Variant.Interfaces;
using Domain.Variant.ValueObjects;
using FluentValidation.TestHelper;
using Tests.TestInfrastructure.Builders;
using CampaignEntity = global::Domain.Campaign.Aggregates.Campaign;
using UserId = global::Domain.User.ValueObjects.UserId;
using Microsoft.Extensions.Options;
using SharedContracts.FeatureManagement;
using Application.Audit.Contracts;
using SharedKernel.Exceptions;
using Application.Pricing.Contracts;
using Application.Pricing.Features.Shared;

namespace Tests.Phase3.Pricing;

public class PriceSuggestionTests : HandlerTestBase
{
    private static readonly DateTime Now = new(2026, 12, 24, 9, 0, 0, DateTimeKind.Utc);

    private readonly IPriceSuggestionRepository _repository = Substitute.For<IPriceSuggestionRepository>();
    private readonly ICampaignRepository _campaigns = Substitute.For<ICampaignRepository>();
    private readonly IVariantRepository _variants = Substitute.For<IVariantRepository>();
    private readonly IAuditService _audit = Substitute.For<IAuditService>();
    private readonly IFeatureManager _features = Substitute.For<IFeatureManager>();

    public PriceSuggestionTests()
    {
        SetUtcNow(Now);
        _features.IsEnabledAsync(FeatureFlags.DynamicPricing).Returns(true);
    }

    private static PriceSuggestion Suggestion(decimal current = 1_000_000m, decimal suggested = 950_000m)
        => PriceSuggestion.Create(
            VariantId.NewId(),
            current,
            suggested,
            "توضیح",
            10m,
            60m,
            30,
            null,
            Now);

    private AcceptPriceSuggestionHandler CreateAccept() => new(
        _repository,
        _campaigns,
        _variants,
        _audit,
        UnitOfWork,
        CurrentUserService,
        _features,
        DateTimeProvider,
        Options.Create(new DynamicPricingOptions()));

    private RejectPriceSuggestionHandler CreateReject() => new(
        _repository,
        _variants,
        _audit,
        UnitOfWork,
        CurrentUserService,
        _features,
        DateTimeProvider);

    [Fact]
    public void Suggestion_RejectsAnIncreaseOrEqualPrice()
    {
        Should.Throw<DomainException>(() => Suggestion(1_000_000m, 1_000_000m));
        Should.Throw<DomainException>(() => Suggestion(1_000_000m, 1_100_000m));
    }

    [Fact]
    public void Suggestion_CannotBeDecidedTwice()
    {
        var suggestion = Suggestion();
        suggestion.Accept(Guid.NewGuid(), null, Now);

        Should.Throw<DomainException>(() => suggestion.Accept(Guid.NewGuid(), null, Now));
        Should.Throw<DomainException>(() => suggestion.Reject("دلیل", null, Now));
    }

    [Fact]
    public void Suggestion_RejectRequiresAReason()
    {
        var suggestion = Suggestion();

        Should.Throw<DomainException>(() => suggestion.Reject("  ", null, Now));
    }

    [Fact]
    public async Task Accept_AppliesThroughAFixedPriceCampaign()
    {
        var suggestion = Suggestion();
        var variant = new ProductVariantBuilder().WithSku("SKU-1").WithSellingPrice(1_000_000m).Build();
        _repository.GetByIdAsync(Arg.Any<PriceSuggestionId>(), Arg.Any<CancellationToken>()).Returns(suggestion);
        _variants.GetByIdAsync(Arg.Any<VariantId>(), Arg.Any<CancellationToken>()).Returns(variant);
        _repository.GetLastAcceptedAtAsync(Arg.Any<VariantId>(), Arg.Any<CancellationToken>()).Returns((DateTime?)null);
        AuthenticateAs(isAdmin: true);

        CampaignEntity? created = null;
        await _campaigns.AddAsync(Arg.Do<CampaignEntity>(c => created = c), Arg.Any<CancellationToken>());

        var result = await CreateAccept().Handle(new AcceptPriceSuggestionCommand(suggestion.Id.Value), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        created.ShouldNotBeNull();
        created!.DiscountType.ShouldBe(CampaignDiscountType.FixedPrice);
        created.DiscountValue.ShouldBe(950_000m);
        created.Targets.Single().TargetId.ShouldBe(suggestion.VariantId.Value);
        suggestion.Status.ShouldBe(PriceSuggestionStatus.Accepted);
        suggestion.CampaignId.ShouldBe(created.Id.Value);
        result.Value.CampaignId.ShouldBe(created.Id.Value);
    }

    [Fact]
    public async Task Accept_RefusesAChangeBeyondTheGuardrail()
    {
        var suggestion = Suggestion(1_000_000m, 700_000m);
        var variant = new ProductVariantBuilder().WithSku("SKU-1").WithSellingPrice(1_000_000m).Build();
        _repository.GetByIdAsync(Arg.Any<PriceSuggestionId>(), Arg.Any<CancellationToken>()).Returns(suggestion);
        _variants.GetByIdAsync(Arg.Any<VariantId>(), Arg.Any<CancellationToken>()).Returns(variant);
        _repository.GetLastAcceptedAtAsync(Arg.Any<VariantId>(), Arg.Any<CancellationToken>()).Returns((DateTime?)null);
        AuthenticateAs(isAdmin: true);

        var result = await CreateAccept().Handle(new AcceptPriceSuggestionCommand(suggestion.Id.Value), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Message.ShouldContain("سقف مجاز");
        suggestion.Status.ShouldBe(PriceSuggestionStatus.Pending);
        await _campaigns.DidNotReceive().AddAsync(Arg.Any<CampaignEntity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Accept_RefusesDuringTheCooldown()
    {
        var suggestion = Suggestion();
        var variant = new ProductVariantBuilder().WithSku("SKU-1").WithSellingPrice(1_000_000m).Build();
        _repository.GetByIdAsync(Arg.Any<PriceSuggestionId>(), Arg.Any<CancellationToken>()).Returns(suggestion);
        _variants.GetByIdAsync(Arg.Any<VariantId>(), Arg.Any<CancellationToken>()).Returns(variant);
        _repository.GetLastAcceptedAtAsync(Arg.Any<VariantId>(), Arg.Any<CancellationToken>()).Returns(Now.AddDays(-1));
        AuthenticateAs(isAdmin: true);

        var result = await CreateAccept().Handle(new AcceptPriceSuggestionCommand(suggestion.Id.Value), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        result.Error.Message.ShouldContain("روز گذشته");
        await _campaigns.DidNotReceive().AddAsync(Arg.Any<CampaignEntity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Accept_RefusesWhenThePriceAlreadyMoved()
    {
        var suggestion = Suggestion(1_000_000m, 950_000m);
        var variant = new ProductVariantBuilder().WithSku("SKU-1").WithSellingPrice(900_000m).Build();
        _repository.GetByIdAsync(Arg.Any<PriceSuggestionId>(), Arg.Any<CancellationToken>()).Returns(suggestion);
        _variants.GetByIdAsync(Arg.Any<VariantId>(), Arg.Any<CancellationToken>()).Returns(variant);
        _repository.GetLastAcceptedAtAsync(Arg.Any<VariantId>(), Arg.Any<CancellationToken>()).Returns((DateTime?)null);
        AuthenticateAs(isAdmin: true);

        var result = await CreateAccept().Handle(new AcceptPriceSuggestionCommand(suggestion.Id.Value), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        await _campaigns.DidNotReceive().AddAsync(Arg.Any<CampaignEntity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Reject_NeverCreatesACampaignAndAuditsTheDecision()
    {
        var suggestion = Suggestion();
        _repository.GetByIdAsync(Arg.Any<PriceSuggestionId>(), Arg.Any<CancellationToken>()).Returns(suggestion);
        AuthenticateAs(isAdmin: true);

        var result = await CreateReject().Handle(
            new RejectPriceSuggestionCommand(suggestion.Id.Value, "سیاست فروش"),
            CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        suggestion.Status.ShouldBe(PriceSuggestionStatus.Rejected);
        suggestion.RejectionReason.ShouldBe("سیاست فروش");
        await _campaigns.DidNotReceive().AddAsync(Arg.Any<CampaignEntity>(), Arg.Any<CancellationToken>());
        await _audit.Received(1).LogAsync(
            "Pricing",
            "RejectPriceSuggestion",
            Arg.Any<IpAddress>(),
            Arg.Any<UserId?>(),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<string?>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Accept_FlagOffNeverTouchesTheCampaigns()
    {
        _features.IsEnabledAsync(FeatureFlags.DynamicPricing).Returns(false);

        var result = await CreateAccept().Handle(new AcceptPriceSuggestionCommand(Guid.NewGuid()), CancellationToken.None);

        result.IsFailure.ShouldBeTrue();
        await _campaigns.DidNotReceive().AddAsync(Arg.Any<CampaignEntity>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Refresh_CreatesOnlyForOverstockedVariantsWithoutAPendingSuggestion()
    {
        var reader = Substitute.For<IPriceSignalReader>();
        reader.ReadSignalsAsync(Arg.Any<int>(), Arg.Any<CancellationToken>()).Returns(
        [
            new PriceSignalDto { VariantId = Guid.NewGuid(), CurrentPrice = 1_000_000m, AverageDailySales = 10m, AvailableStock = 600 },
            new PriceSignalDto { VariantId = Guid.NewGuid(), CurrentPrice = 1_000_000m, AverageDailySales = 10m, AvailableStock = 100 }
        ]);
        _repository.HasPendingForVariantAsync(Arg.Any<VariantId>(), Arg.Any<CancellationToken>()).Returns(false);

        var added = new List<PriceSuggestion>();
        await _repository.AddAsync(Arg.Do<PriceSuggestion>(s => added.Add(s)), Arg.Any<CancellationToken>());

        var result = await new RefreshPriceSuggestionsHandler(
                reader,
                _repository,
                UnitOfWork,
                _features,
                DateTimeProvider,
                Options.Create(new DynamicPricingOptions()))
            .Handle(new RefreshPriceSuggestionsCommand(), CancellationToken.None);

        result.IsSuccess.ShouldBeTrue();
        result.Value.ShouldBe(1);
        added.ShouldHaveSingleItem();
        added[0].SuggestedPrice.ShouldBe(950_000m);
        added[0].Explanation.ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public void Validators_RequireTheIdsAndARejectReason()
    {
        new AcceptPriceSuggestionValidator()
            .TestValidate(new AcceptPriceSuggestionCommand(Guid.Empty))
            .ShouldHaveValidationErrorFor(x => x.Id);

        var reject = new RejectPriceSuggestionValidator()
            .TestValidate(new RejectPriceSuggestionCommand(Guid.NewGuid(), string.Empty));
        reject.ShouldHaveValidationErrorFor(x => x.Reason);

        new RejectPriceSuggestionValidator()
            .TestValidate(new RejectPriceSuggestionCommand(Guid.Empty, "دلیل"))
            .ShouldHaveValidationErrorFor(x => x.Id);
    }
}
