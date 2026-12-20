using Application.Order.Features.Shared;
using Application.Payment.Contracts;
using Application.Payment.Features.Shared;
using Domain.Order.ValueObjects;
using Domain.Payment.ValueObjects;
using Domain.User.Aggregates;
using Infrastructure.Discount.Repositories;
using Infrastructure.Order.Repositories;
using Application.Order.Features.Commands.CheckoutFromCart.Services;
using Infrastructure.Payment.Repositories;
using Infrastructure.Payment.Services;
using Application.Payment.Options;
using Infrastructure.Persistence;
using Microsoft.Extensions.Options;
using Npgsql;

namespace Tests.Integration.Order;

[Trait("Category", "Integration")]
[Collection(nameof(DatabaseCollection))]
public sealed class CheckoutPaymentPersistenceIntegrationTests(PostgresContainerFixture fixture)
    : IntegrationTestBase(fixture)
{
    [SkippableFact]
    public async Task CompletePaymentInitiationAsync_WhenRetriedWithSameAuthority_PersistsOneTransaction()
    {
        var (user, order) = await SeedOrderAsync();
        var service = BuildPaymentService(Context, out var unitOfWork);
        var initiation = new PaymentInitiationResult(
            "A" + new string('4', 24),
            "https://pay.example/authority",
            Guid.NewGuid());

        var first = await service.CompletePaymentInitiationAsync(
            order.Id, user.Id, order.FinalAmount, PaymentMethodCode.Zarinpal, initiation);
        var second = await service.CompletePaymentInitiationAsync(
            order.Id, user.Id, order.FinalAmount, PaymentMethodCode.Zarinpal, initiation);

        first.TransactionId.ShouldBe(initiation.TransactionId);
        second.TransactionId.ShouldBe(initiation.TransactionId);
        await using var verify = Fixture.CreateContext();
        (await verify.PaymentTransactions.CountAsync(t => t.Authority == initiation.Authority)).ShouldBe(1);
        var persisted = await verify.PaymentTransactions.SingleAsync(t => t.Authority == initiation.Authority);
        persisted.Id.Value.ShouldBe(initiation.TransactionId);
        persisted.Amount.Amount.ShouldBe(order.FinalAmount.Amount);
        persisted.Status.ShouldBe(PaymentStatus.Pending);
    }

    [SkippableFact]
    public async Task CompletePaymentInitiationAsync_WhenSecondTransactionLosesConcurrency_RollsBackPaymentInsert()
    {
        var (user, order) = await SeedOrderAsync();
        var staleOrderRepository = new OrderRepository(Context);
        var staleOrder = await staleOrderRepository.FindByIdAsync(order.Id);
        staleOrder.ShouldNotBeNull();

        await using (var competing = Fixture.CreateContext())
        {
            var competingOrder = await new OrderRepository(competing).FindByIdAsync(order.Id);
            competingOrder.ShouldNotBeNull();
            competingOrder!.MoveToPending();
            await competing.SaveChangesAsync();
        }

        var service = BuildPaymentService(Context, out var unitOfWork);
        var initiation = new PaymentInitiationResult(
            "A" + new string('5', 24),
            "https://pay.example/authority",
            Guid.NewGuid());

        await Should.ThrowAsync<DbUpdateConcurrencyException>(() =>
            unitOfWork.ExecuteTransactionAsync(
                cancellationToken => service.CompletePaymentInitiationAsync(
                    staleOrder!.Id,
                    user.Id,
                    staleOrder.FinalAmount,
                    PaymentMethodCode.Zarinpal,
                    initiation,
                    cancellationToken),
                _ => true,
                CancellationToken.None));

        Context.ChangeTracker.Entries().ShouldBeEmpty();
        await using var verify = Fixture.CreateContext();
        (await verify.PaymentTransactions.CountAsync(t => t.Authority == initiation.Authority)).ShouldBe(0);
        var persistedOrder = await verify.Orders.SingleAsync(o => o.Id == order.Id);
        persistedOrder.IsPaid.ShouldBeFalse();
        persistedOrder.PaymentTransactionId.ShouldBeNull();
    }

    [SkippableFact]
    public async Task CreateAsync_WhenTwoRequestsRaceWithSameIdempotencyKey_PersistsOneOrder()
    {
        var (user, existingOrder) = await SeedOrderAsync();
        var existingItem = existingOrder.OrderItems.Single();
        var snapshot = new OrderItemSnapshotBuilder()
            .WithVariantId(existingItem.VariantId)
            .WithProductId(existingItem.ProductId)
            .WithProductName(global::Domain.Product.ValueObjects.ProductName.Create(existingItem.ProductName))
            .WithSku(global::Domain.Variant.ValueObjects.Sku.Create(existingItem.Sku))
            .WithUnitPrice(existingItem.UnitPrice)
            .WithQuantity(existingItem.Quantity)
            .Build();
        var idempotencyKey = Guid.NewGuid();
        await using var firstContext = Fixture.CreateContext();
        await using var secondContext = Fixture.CreateContext();
        var ready = 0;
        var start = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        async Task<bool> CreateAsync(DBContext context)
        {
            var service = BuildOrderCreationService(context);
            if (Interlocked.Increment(ref ready) == 2)
                start.SetResult();

            await start.Task;
            try
            {
                var result = await service.CreateAsync(
                    user.Id.Value,
                    ReceiverInfo.Create("Ali Rezaei", "09121234567"),
                    DeliveryAddress.Create("Tehran", "Tehran", "Valiasr St 123", "1234567890"),
                    [snapshot],
                    Money.FromDecimal(0m),
                    Money.FromDecimal(0m),
                    null,
                    idempotencyKey,
                    CancellationToken.None);
                return result.IsSuccess;
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: "23505" })
            {
                return false;
            }
        }

        var outcomes = await Task.WhenAll(CreateAsync(firstContext), CreateAsync(secondContext));

        outcomes.Count(success => success).ShouldBe(1);
        await using var verify = Fixture.CreateContext();
        (await verify.Orders.CountAsync(o => o.IdempotencyKey == idempotencyKey)).ShouldBe(1);
    }

    private CheckoutOrderCreationService BuildOrderCreationService(DBContext context)
    {
        DateTimeProvider.Today.Returns(new DateOnly(2026, 12, 6));
        return new CheckoutOrderCreationService(
            new OrderRepository(context),
            new DiscountRepository(context),
            new UnitOfWork(context, new PostCommitActions(), Substitute.For<ILogger<UnitOfWork>>()),
            DateTimeProvider);
    }

    private PaymentService BuildPaymentService(DBContext context, out IUnitOfWork unitOfWork)
    {
        var gateway = Substitute.For<IPaymentGateway>();
        gateway.GatewayName.Returns(PaymentMethodCode.Zarinpal);
        var gatewayFactory = Substitute.For<IPaymentGatewayFactory>();
        gatewayFactory.GetGateway(Arg.Any<string>()).Returns(gateway);
        var currentUser = Substitute.For<ICurrentUserService>();
        currentUser.FrontendBaseUrl.Returns("https://shop.example.com");
        DateTimeProvider.UtcNow.Returns(new DateTime(2026, 12, 6, 10, 0, 0, DateTimeKind.Utc));
        unitOfWork = new UnitOfWork(context, new PostCommitActions(), Substitute.For<ILogger<UnitOfWork>>());

        return new PaymentService(
            new PaymentRepository(context),
            new OrderRepository(context),
            gatewayFactory,
            unitOfWork,
            DateTimeProvider,
            AuditService,
            Options.Create(new ZarinPalOptions
            {
                StartPayBaseUrl = "https://pay.example/StartPay",
                UseSandbox = false
            }),
            currentUser,
            Substitute.For<IPaymentCallbackNonceService>());
    }

    private async Task<(User user, global::Domain.Order.Aggregates.Order order)> SeedOrderAsync()
    {
        var user = await SeedUserAsync();
        var (brand, category) = await SeedBrandWithCategoryAsync();
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var product = new ProductBuilder()
            .WithName($"Checkout Product {suffix}")
            .WithSlug($"checkout-product-{suffix}")
            .WithBrandId(brand.Id)
            .WithCategoryId(category.Id)
            .Build();
        product.ClearDomainEvents();
        Context.Products.Add(product);
        await Context.SaveChangesAsync();

        var variant = new ProductVariantBuilder()
            .WithProductId(product.Id)
            .WithSku($"SKU-{Guid.NewGuid():N}"[..20])
            .WithSellingPrice(200_000m)
            .Build();
        variant.ClearDomainEvents();
        Context.ProductVariants.Add(variant);
        await Context.SaveChangesAsync();

        var snapshot = new OrderItemSnapshotBuilder()
            .WithVariantId(variant.Id)
            .WithProductId(product.Id)
            .WithProductName(product.Name)
            .WithSku(variant.Sku)
            .WithUnitPrice(200_000m)
            .WithQuantity(1)
            .Build();
        var order = new OrderBuilder()
            .WithUserId(user.Id)
            .WithItemSnapshots(snapshot)
            .Build();
        order.ClearDomainEvents();
        Context.Orders.Add(order);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();
        return (user, order);
    }
}
