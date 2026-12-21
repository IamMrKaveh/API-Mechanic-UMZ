using System.Reflection;
using Application.Cache.Contracts;
using Application.Search.Features.Shared;
using Infrastructure.BackgroundJobs;
using Infrastructure.Persistence.Context;
using Infrastructure.Search;
using Infrastructure.Search.Contracts;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Tests.Integration.BackgroundJobs;

[Trait("Category", "Integration")]
[Collection(nameof(DatabaseCollection))]
public sealed class ElasticsearchOutboxProcessingIntegrationTests(PostgresContainerFixture fixture)
    : IntegrationTestBase(fixture)
{
    private IElasticsearchIndexer _indexer = null!;

    public override async Task InitializeAsync()
    {
        await base.InitializeAsync();
        _indexer = Substitute.For<IElasticsearchIndexer>();
        _indexer.IndexDocumentAsync(
                Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);
    }

    private async Task InvokeJobAsync(string methodName, int batchSize = 10, int maxRetries = 5)
    {
        var now = TestClock.UtcNow;
        DateTimeProvider.UtcNow.Returns(now);

        await using var jobContext = Fixture.CreateContext();
        var services = new ServiceCollection();
        services.AddScoped<DBContext>(_ => jobContext);
        services.AddScoped<IElasticsearchIndexer>(_ => _indexer);
        await using var provider = services.BuildServiceProvider();

        var job = new ElasticsearchOutboxJob(
            provider.GetRequiredService<IServiceScopeFactory>(),
            AuditService,
            Substitute.For<IDistributedLock>(),
            new ConfigurationBuilder().Build(),
            DateTimeProvider);

        var method = typeof(ElasticsearchOutboxJob)
            .GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Instance);
        method.ShouldNotBeNull();

        var task = (Task)method!.Invoke(job, [batchSize, maxRetries, CancellationToken.None])!;
        await task;
    }

    [SkippableFact]
    public async Task ProcessOutbox_WhenIndexingSucceeds_MarksMessageProcessed()
    {
        var message = ElasticsearchOutboxMessage.Create("Product", Guid.NewGuid(), "{}", "Update");
        Context.ElasticsearchOutboxMessages.Add(message);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();

        await InvokeJobAsync("ProcessOutboxMessagesAsync");

        await using var verify = Fixture.CreateContext();
        var persisted = await verify.ElasticsearchOutboxMessages.SingleAsync(m => m.Id == message.Id);
        persisted.ProcessedAt.ShouldNotBeNull();
        persisted.Error.ShouldBeNull();
        await _indexer.Received(1).IndexDocumentAsync(
            "Product", message.EntityId, "{}", "Update", Arg.Any<CancellationToken>());
    }

    [SkippableFact]
    public async Task ProcessOutbox_WhenIndexingReturnsFalse_MarksFailedWithRetryScheduled()
    {
        _indexer.IndexDocumentAsync(
                Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(false);

        var message = ElasticsearchOutboxMessage.Create("Product", Guid.NewGuid(), "{}", "Update");
        Context.ElasticsearchOutboxMessages.Add(message);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();

        await InvokeJobAsync("ProcessOutboxMessagesAsync");

        await using var verify = Fixture.CreateContext();
        var persisted = await verify.ElasticsearchOutboxMessages.SingleAsync(m => m.Id == message.Id);
        persisted.ProcessedAt.ShouldBeNull();
        persisted.RetryCount.ShouldBe(1);
        persisted.IsPoisoned.ShouldBeFalse();
        persisted.NextAttemptAt.ShouldNotBeNull();
    }

    [SkippableFact]
    public async Task ProcessOutbox_WhenIndexerThrowsAtMaxRetries_MarksPoisoned()
    {
        _indexer.IndexDocumentAsync(
                Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns<Task<bool>>(_ => throw new InvalidOperationException("es down"));

        var message = ElasticsearchOutboxMessage.Create("Product", Guid.NewGuid(), "{}", "Update");
        for (var i = 0; i < 4; i++)
            message.MarkFailed("previous failure", TimeSpan.Zero);
        Context.ElasticsearchOutboxMessages.Add(message);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();

        await InvokeJobAsync("ProcessOutboxMessagesAsync", maxRetries: 5);

        await using var verify = Fixture.CreateContext();
        var persisted = await verify.ElasticsearchOutboxMessages.SingleAsync(m => m.Id == message.Id);
        persisted.IsPoisoned.ShouldBeTrue();
        persisted.Error!.ShouldContain("Exceeded max retries");
    }

    [SkippableFact]
    public async Task ProcessDeadLetter_WhenIndexingSucceeds_MarksRecovered()
    {
        var operation = new FailedElasticOperation
        {
            Id = Guid.NewGuid(),
            EntityType = "Product",
            EntityId = Guid.NewGuid().ToString(),
            Document = "{}",
            Error = "previous failure",
            Status = "Pending",
            RetryCount = 0,
            CreatedAt = TestClock.UtcNow,
        };
        Context.FailedElasticOperations.Add(operation);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();

        await InvokeJobAsync("ProcessDeadLetterQueueAsync");

        await using var verify = Fixture.CreateContext();
        var persisted = await verify.FailedElasticOperations.SingleAsync(o => o.Id == operation.Id);
        persisted.Status.ShouldBe("Recovered");
        persisted.Error.ShouldBe("");
    }

    [SkippableFact]
    public async Task ProcessDeadLetter_WhenEntityIdIsNotGuid_MarksPoisoned()
    {
        var operation = new FailedElasticOperation
        {
            Id = Guid.NewGuid(),
            EntityType = "Product",
            EntityId = "not-a-guid",
            Document = "{}",
            Error = "previous failure",
            Status = "Pending",
            RetryCount = 0,
            CreatedAt = TestClock.UtcNow,
        };
        Context.FailedElasticOperations.Add(operation);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();

        await InvokeJobAsync("ProcessDeadLetterQueueAsync");

        await using var verify = Fixture.CreateContext();
        var persisted = await verify.FailedElasticOperations.SingleAsync(o => o.Id == operation.Id);
        persisted.Status.ShouldBe("Poisoned");
        persisted.Error.ShouldContain("Invalid entity id");
    }

    [SkippableFact]
    public async Task ProcessDeadLetter_WhenIndexingKeepsFailingAtMaxRetries_MarksPoisoned()
    {
        _indexer.IndexDocumentAsync(
                Arg.Any<string>(), Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(false);

        var operation = new FailedElasticOperation
        {
            Id = Guid.NewGuid(),
            EntityType = "Product",
            EntityId = Guid.NewGuid().ToString(),
            Document = "{}",
            Error = "previous failure",
            Status = "Pending",
            RetryCount = 4,
            CreatedAt = TestClock.UtcNow,
        };
        Context.FailedElasticOperations.Add(operation);
        await Context.SaveChangesAsync();
        Context.ChangeTracker.Clear();

        await InvokeJobAsync("ProcessDeadLetterQueueAsync", maxRetries: 5);

        await using var verify = Fixture.CreateContext();
        var persisted = await verify.FailedElasticOperations.SingleAsync(o => o.Id == operation.Id);
        persisted.RetryCount.ShouldBe(5);
        persisted.Status.ShouldBe("Poisoned");
    }
}
