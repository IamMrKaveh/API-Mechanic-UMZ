using Application.Cart.Options;
using Application.Cart.Services;
using Domain.Cart.Aggregates;
using Domain.Cart.Enum;
using Domain.Cart.ValueObjects;
using Domain.Discount.ValueObjects;
using Domain.Product.ValueObjects;
using Domain.User.ValueObjects;
using Domain.Variant.ValueObjects;
using SharedKernel.ValueObjects;
using CartAggregate = Domain.Cart.Aggregates.Cart;

namespace Tests.Application.Cart.Services;

public class CartRecoveryDecisionServiceTests
{
    private static readonly DateTime Now = new(2026, 12, 21, 12, 0, 0, DateTimeKind.Utc);
    private static readonly CartRecoveryOptions Options = new();

    private static CartAggregate CreateCart(DateTime? lastActivity = null, bool empty = false)
    {
        var cart = CartAggregate.CreateForUser(UserId.NewId(), lastActivity ?? Now);
        if (!empty)
        {
            cart.AddItem(
                VariantId.NewId(),
                ProductId.NewId(),
                ProductName.Create("کالا"),
                Sku.Create("SKU-1"),
                Money.Create(100_000m),
                Money.Create(120_000m),
                1,
                lastActivity ?? Now);
        }

        return cart;
    }

    [Fact]
    public void DecideNextAction_BeforeThreshold_ReturnsNone()
    {
        var cart = CreateCart(Now.AddMinutes(-30));
        var journey = CartRecoveryJourney.Create(cart.Id, cart.UserId!, Now.AddMinutes(-30));

        var action = CartRecoveryDecisionService.DecideNextAction(journey, cart, Now, Options);

        action.ShouldBe(CartRecoveryAction.None);
    }

    [Fact]
    public void DecideNextAction_AfterSixtyMinutes_ReturnsSendNotification()
    {
        var cart = CreateCart(Now.AddMinutes(-61));
        var journey = CartRecoveryJourney.Create(cart.Id, cart.UserId!, Now.AddMinutes(-61));

        var action = CartRecoveryDecisionService.DecideNextAction(journey, cart, Now, Options);

        action.ShouldBe(CartRecoveryAction.SendNotification);
    }

    [Fact]
    public void DecideNextAction_AfterNotificationAndSmsDelay_ReturnsSendSms()
    {
        var cart = CreateCart(Now.AddHours(-25));
        var journey = CartRecoveryJourney.Create(cart.Id, cart.UserId!, Now.AddHours(-25));
        journey.MarkNotified(Now.AddHours(-24));

        var action = CartRecoveryDecisionService.DecideNextAction(journey, cart, Now, Options);

        action.ShouldBe(CartRecoveryAction.SendSms);
    }

    [Fact]
    public void DecideNextAction_AfterSmsSkippedAndDiscountDelay_ReturnsIssueDiscount()
    {
        var cart = CreateCart(Now.AddHours(-49));
        var journey = CartRecoveryJourney.Create(cart.Id, cart.UserId!, Now.AddHours(-49));
        journey.MarkNotified(Now.AddHours(-48));
        journey.SkipSms(Now.AddHours(-24));

        var action = CartRecoveryDecisionService.DecideNextAction(journey, cart, Now, Options);

        action.ShouldBe(CartRecoveryAction.IssueDiscount);
    }

    [Fact]
    public void DecideNextAction_WhenCartIsEmpty_ReturnsCancel()
    {
        var cart = CreateCart(Now.AddHours(-49), empty: true);
        var journey = CartRecoveryJourney.Create(cart.Id, cart.UserId!, Now.AddHours(-49));

        var action = CartRecoveryDecisionService.DecideNextAction(journey, cart, Now, Options);

        action.ShouldBe(CartRecoveryAction.Cancel);
    }

    [Fact]
    public void DecideNextAction_WhenCartCheckedOut_ReturnsCancel()
    {
        var cart = CreateCart(Now.AddHours(-49));
        cart.Checkout(Now);
        var journey = CartRecoveryJourney.Create(cart.Id, cart.UserId!, Now.AddHours(-49));

        var action = CartRecoveryDecisionService.DecideNextAction(journey, cart, Now, Options);

        action.ShouldBe(CartRecoveryAction.Cancel);
    }

    [Fact]
    public void DecideNextAction_WhenJourneyIsNotActive_ReturnsNone()
    {
        var cart = CreateCart(Now.AddHours(-49));
        var journey = CartRecoveryJourney.Create(cart.Id, cart.UserId!, Now.AddHours(-49));
        journey.Cancel(Now.AddHours(-1));

        var action = CartRecoveryDecisionService.DecideNextAction(journey, cart, Now, Options);

        action.ShouldBe(CartRecoveryAction.None);
    }

    [Fact]
    public void IsEligible_WhenOrderExists_ReturnsFalse()
    {
        var cart = CreateCart(Now.AddHours(-2));

        var eligible = CartRecoveryDecisionService.IsEligible(cart, hasActiveOrder: true, false, Now, Options);

        eligible.ShouldBeFalse();
    }

    [Fact]
    public void IsEligible_WithinWeeklyCap_ReturnsFalse()
    {
        var cart = CreateCart(Now.AddHours(-2));

        var eligible = CartRecoveryDecisionService.IsEligible(cart, false, hasJourneyWithinCap: true, Now, Options);

        eligible.ShouldBeFalse();
    }

    [Fact]
    public void IsEligible_GuestCart_ReturnsFalse()
    {
        var cart = CartAggregate.CreateForGuest(GuestToken.Generate(), Now.AddHours(-2));

        var eligible = CartRecoveryDecisionService.IsEligible(cart, false, false, Now, Options);

        eligible.ShouldBeFalse();
    }

    [Fact]
    public void IsEligible_WhenAllConditionsMet_ReturnsTrue()
    {
        var cart = CreateCart(Now.AddHours(-2));

        var eligible = CartRecoveryDecisionService.IsEligible(cart, false, false, Now, Options);

        eligible.ShouldBeTrue();
    }

    [Fact]
    public void Journey_MarkNotified_IsIdempotent()
    {
        var journey = CartRecoveryJourney.Create(CartId.NewId(), UserId.NewId(), Now);

        journey.MarkNotified(Now).ShouldBeTrue();
        journey.MarkNotified(Now.AddMinutes(1)).ShouldBeFalse();
        journey.NotifiedAt.ShouldBe(Now);
    }
}
