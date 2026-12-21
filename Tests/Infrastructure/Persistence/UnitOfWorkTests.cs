using Infrastructure.Persistence;
using Infrastructure.Persistence.Context;
using Infrastructure.Persistence.Interceptors;
using Infrastructure.Persistence.Outbox;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Hosting;
using SharedKernel.Abstractions.Interfaces;

namespace Tests.Infrastructure.Persistence;

[Trait("Category", "Integration")]
[Collection(nameof(DatabaseCollection))]
public class UnitOfWorkTests(PostgresContainerFixture fixture) : IAsyncLifetime
{
    private readonly PostgresContainerFixture _fixture = fixture; private DBContext _context = null!; private ILogger<UnitOfWork> _logger = null!; private IHostEnvironment _environment = null!;

    public Task InitializeAsync()
    {
        Skip.IfNot(_fixture.IsDockerAvailable, _fixture.UnavailabilityReason ?? "Docker engine not available.");

        _context = _fixture.CreateContext();
        _logger = Substitute.For<ILogger<UnitOfWork>>();
        _environment = Substitute.For<IHostEnvironment>();
        _environment.EnvironmentName = Environments.Production;
        return Task.CompletedTask;
    }

    public async Task DisposeAsync()
    {
        if (!_fixture.IsDockerAvailable)
            return;

        await _fixture.ResetAsync();
    }

    private DBContext CreateFreshContext()
    {
        var options = new DbContextOptionsBuilder<DBContext>()
            .UseNpgsql(_fixture.ConnectionString)
            .Options;

        return new DBContext(
            options,
            new AuditableEntityInterceptor(Substitute.For<IDateTimeProvider>()),
            new DomainEventInterceptor(Substitute.For<IOutboxEventTypeRegistry>(), Substitute.For<ILogger<DomainEventInterceptor>>()));
    }

    [SkippableFact]
    public async Task SaveChangesAsync_WithPendingInsert_PersistsChangesToDatabase()
    {
        var message = OutboxMessage.Create("SampleEvent", "{}", TestClock.UtcNow);
        _context.OutboxMessages.Add(message);

        var sut = new UnitOfWork(_context, new PostCommitActions(), _logger);

        await sut.SaveChangesAsync();

        await using var verifyContext = CreateFreshContext();
        var persisted = await verifyContext.OutboxMessages.FirstOrDefaultAsync(m => m.Id == message.Id);
        persisted.ShouldNotBeNull();
        persisted.Type.ShouldBe("SampleEvent");
    }

    [SkippableFact]
    public async Task ExecuteStrategyAsync_WhenOperationSucceeds_CommitsChanges()
    {
        var sut = new UnitOfWork(_context, new PostCommitActions(), _logger);
        var message = OutboxMessage.Create("SampleEvent", "{}", TestClock.UtcNow);

        var result = await sut.ExecuteStrategyAsync(async ct =>
        {
            _context.OutboxMessages.Add(message);
            await _context.SaveChangesAsync(ct);
            return message.Id;
        });

        result.ShouldBe(message.Id);

        await using var verifyContext = CreateFreshContext();
        var persisted = await verifyContext.OutboxMessages.FirstOrDefaultAsync(m => m.Id == message.Id);
        persisted.ShouldNotBeNull();
    }

    [SkippableFact]
    public async Task ExecuteStrategyAsync_WhenOperationThrows_RollsBackChangesAndRethrows()
    {
        var sut = new UnitOfWork(_context, new PostCommitActions(), _logger);
        var message = OutboxMessage.Create("SampleEvent", "{}", TestClock.UtcNow);

        await Should.ThrowAsync<InvalidOperationException>(async () =>
            await sut.ExecuteStrategyAsync<int>(async ct =>
            {
                _context.OutboxMessages.Add(message);
                await _context.SaveChangesAsync(ct);
                throw new InvalidOperationException("intentional");
            }));

        await using var verifyContext = CreateFreshContext();
        var persisted = await verifyContext.OutboxMessages.FirstOrDefaultAsync(m => m.Id == message.Id);
        persisted.ShouldBeNull();
    }

    [SkippableFact]
    public async Task ExecuteStrategyAsync_WithActiveTransaction_JoinsTheAmbientTransaction()
    {
        var sut = new UnitOfWork(_context, new PostCommitActions(), _logger);

        await using var outer = await _context.Database.BeginTransactionAsync();

        var executionCount = 0;

        var result = await sut.ExecuteStrategyAsync(_ =>
        {
            executionCount++;
            return Task.FromResult(42);
        });

        result.ShouldBe(42);
        executionCount.ShouldBe(1);

        await outer.RollbackAsync();
    }

    [SkippableFact]
    public async Task ExecuteStrategyAsync_WithActiveTransactionAndFailingOperation_RollsBackToTheSavepoint()
    {
        var sut = new UnitOfWork(_context, new PostCommitActions(), _logger);
        var message = OutboxMessage.Create("SavepointEvent", "{}", TestClock.UtcNow);

        await using var outer = await _context.Database.BeginTransactionAsync();

        await Should.ThrowAsync<InvalidOperationException>(async () =>
            await sut.ExecuteStrategyAsync<int>(async ct =>
            {
                _context.OutboxMessages.Add(message);
                await _context.SaveChangesAsync(ct);
                throw new InvalidOperationException("intentional");
            }));

        // The savepoint rolled the failed operation back, so its row is gone even
        // though the ambient transaction is still open.
        await using var verifyContext = CreateFreshContext();
        var persisted = await verifyContext.OutboxMessages.FirstOrDefaultAsync(m => m.Id == message.Id);
        persisted.ShouldBeNull();

        await outer.RollbackAsync();
    }

    [SkippableFact]
    public async Task ExecuteTransactionAsync_WhenTheResultIsRejected_RollsBackTheChanges()
    {
        var sut = new UnitOfWork(_context, new PostCommitActions(), _logger);
        var message = OutboxMessage.Create("RejectedEvent", "{}", TestClock.UtcNow);

        var result = await sut.ExecuteTransactionAsync<string>(
            async ct =>
            {
                _context.OutboxMessages.Add(message);
                await _context.SaveChangesAsync(ct);
                return "rejected";
            },
            _ => false);

        result.ShouldBe("rejected");

        await using var verifyContext = CreateFreshContext();
        var persisted = await verifyContext.OutboxMessages.FirstOrDefaultAsync(m => m.Id == message.Id);
        persisted.ShouldBeNull();
    }

    [SkippableFact]
    public async Task ExecuteTransactionAsync_WhenTheResultIsAccepted_CommitsTheChanges()
    {
        var sut = new UnitOfWork(_context, new PostCommitActions(), _logger);
        var message = OutboxMessage.Create("AcceptedEvent", "{}", TestClock.UtcNow);

        var result = await sut.ExecuteTransactionAsync<string>(
            async ct =>
            {
                _context.OutboxMessages.Add(message);
                await _context.SaveChangesAsync(ct);
                return "accepted";
            },
            _ => true);

        result.ShouldBe("accepted");

        await using var verifyContext = CreateFreshContext();
        var persisted = await verifyContext.OutboxMessages.FirstOrDefaultAsync(m => m.Id == message.Id);
        persisted.ShouldNotBeNull();
    }

    [SkippableFact]
    public async Task SaveChangesAsync_AfterDispose_ThrowsObjectDisposedException()
    {
        var sut = new UnitOfWork(_context, new PostCommitActions(), _logger);
        sut.Dispose();

        await Should.ThrowAsync<ObjectDisposedException>(async () => await sut.SaveChangesAsync());
    }

    [SkippableFact]
    public async Task ExecuteStrategyAsync_AfterDispose_ThrowsObjectDisposedException()
    {
        var sut = new UnitOfWork(_context, new PostCommitActions(), _logger);
        sut.Dispose();

        await Should.ThrowAsync<ObjectDisposedException>(async () =>
            await sut.ExecuteStrategyAsync(_ => Task.FromResult(0)));
    }

    [SkippableFact]
    public async Task DisposeAsync_IsIdempotent()
    {
        var sut = new UnitOfWork(_context, new PostCommitActions(), _logger);

        await sut.DisposeAsync();
        await sut.DisposeAsync();

        await Should.ThrowAsync<ObjectDisposedException>(async () => await sut.SaveChangesAsync());
    }

    [SkippableFact]
    public async Task IsInTransaction_ReflectsTheAmbientTransaction()
    {
        var sut = new UnitOfWork(_context, new PostCommitActions(), _logger);

        sut.IsInTransaction.ShouldBeFalse();

        await using var transaction = await _context.Database.BeginTransactionAsync();

        sut.IsInTransaction.ShouldBeTrue();

        await transaction.RollbackAsync();
    }

    [SkippableFact]
    public async Task ExecuteTransactionAsync_ClearsActionsLeftOverFromAPreviousAttempt()
    {
        var postCommitActions = new PostCommitActions();
        var sut = new UnitOfWork(
            _context,
            postCommitActions,
            _logger,
            _ => new RetryOnceExecutionStrategy());

        var attempts = 0;
        var firstAttemptActionRan = 0;
        var secondAttemptActionRan = 0;

        var result = await sut.ExecuteTransactionAsync<int>(
            _ =>
            {
                attempts++;

                if (attempts == 1)
                {
                    postCommitActions.Enqueue(_ =>
                    {
                        firstAttemptActionRan++;
                        return Task.FromResult(ServiceResult.Success());
                    });

                    throw new TransientTestException("transient");
                }

                postCommitActions.Enqueue(_ =>
                {
                    secondAttemptActionRan++;
                    return Task.FromResult(ServiceResult.Success());
                });

                return Task.FromResult(1);
            },
            _ => true);

        result.ShouldBe(1);
        attempts.ShouldBe(2);

        postCommitActions.Count.ShouldBe(1);

        var drained = await postCommitActions.DrainAsync(0);

        drained.Count.ShouldBe(1);
        drained[0].IsSuccess.ShouldBeTrue();
        secondAttemptActionRan.ShouldBe(1);
        firstAttemptActionRan.ShouldBe(0);
    }

    [SkippableFact]
    public async Task ExecuteTransactionAsync_WhenTheResultIsRejected_ClearsTheQueuedActions()
    {
        var postCommitActions = new PostCommitActions();
        var sut = new UnitOfWork(_context, postCommitActions, _logger);
        var invoked = 0;

        var result = await sut.ExecuteTransactionAsync<string>(
            _ =>
            {
                postCommitActions.Enqueue(_ => { invoked++; return Task.FromResult(ServiceResult.Success()); });
                return Task.FromResult("rejected");
            },
            _ => false);

        result.ShouldBe("rejected");
        postCommitActions.Count.ShouldBe(0);
        invoked.ShouldBe(0);
    }

    [SkippableFact]
    public async Task ExecuteTransactionAsync_WhenTheResultIsAccepted_KeepsTheQueuedActionsForTheDrain()
    {
        var postCommitActions = new PostCommitActions();
        var sut = new UnitOfWork(_context, postCommitActions, _logger);

        await sut.ExecuteTransactionAsync<string>(
            _ =>
            {
                postCommitActions.Enqueue(_ => Task.FromResult(ServiceResult.Success()));
                return Task.FromResult("accepted");
            },
            _ => true);

        postCommitActions.Count.ShouldBe(1);
    }

    [SkippableFact]
    public async Task ExecuteTransactionAsync_InsideAmbientTransaction_DropsOnlyTheActionsOfTheRolledBackOperation()
    {
        var postCommitActions = new PostCommitActions();
        var sut = new UnitOfWork(_context, postCommitActions, _logger);

        await using var outer = await _context.Database.BeginTransactionAsync();

        postCommitActions.Enqueue(_ => Task.FromResult(ServiceResult.Success()));
        var outerCount = postCommitActions.Count;

        await Should.ThrowAsync<InvalidOperationException>(async () =>
            await sut.ExecuteTransactionAsync<int>(
                _ =>
                {
                    postCommitActions.Enqueue(_ => Task.FromResult(ServiceResult.Success()));
                    throw new InvalidOperationException("intentional");
                },
                _ => true));

        postCommitActions.Count.ShouldBe(outerCount);

        await outer.RollbackAsync();
    }

    [SkippableFact]
    public async Task ExecuteTransactionAsync_InsideAmbientTransaction_WhenTheResultIsRejected_RollsBackToTheSavepoint()
    {
        var postCommitActions = new PostCommitActions();
        var sut = new UnitOfWork(_context, postCommitActions, _logger);
        var message = OutboxMessage.Create("RejectedSavepointEvent", "{}", TestClock.UtcNow);

        await using var outer = await _context.Database.BeginTransactionAsync();

        postCommitActions.Enqueue(_ => Task.FromResult(ServiceResult.Success()));
        var outerCount = postCommitActions.Count;

        var result = await sut.ExecuteTransactionAsync<string>(
            async ct =>
            {
                _context.OutboxMessages.Add(message);
                await _context.SaveChangesAsync(ct);
                postCommitActions.Enqueue(_ => Task.FromResult(ServiceResult.Success()));
                return "rejected";
            },
            _ => false);

        result.ShouldBe("rejected");
        postCommitActions.Count.ShouldBe(outerCount);

        await using var verifyContext = CreateFreshContext();
        var persisted = await verifyContext.OutboxMessages.FirstOrDefaultAsync(m => m.Id == message.Id);
        persisted.ShouldBeNull();

        await outer.RollbackAsync();
    }

    [SkippableFact]
    public async Task ExecuteTransactionAsync_KeepsActionsQueuedBeforeTheTransaction()
    {
        var postCommitActions = new PostCommitActions();
        var sut = new UnitOfWork(_context, postCommitActions, _logger);
        var outer = 0;

        postCommitActions.Enqueue(_ => { outer++; return Task.FromResult(ServiceResult.Success()); });
        var outerMark = postCommitActions.Mark();

        await sut.ExecuteTransactionAsync<int>(_ => Task.FromResult(1), _ => true);

        postCommitActions.Count.ShouldBe(outerMark);
        outer.ShouldBe(0);
    }

    private sealed class TransientTestException(string message) : Exception(message);

    private sealed class RetryOnceExecutionStrategy : IExecutionStrategy
    {
        public bool RetriesOnFailure => true;

        public TResult Execute<TState, TResult>(
            TState state,
            Func<DbContext, TState, TResult> operation,
            Func<DbContext, TState, ExecutionResult<TResult>>? verifySucceeded)
            => throw new NotSupportedException();

        public async Task<TResult> ExecuteAsync<TState, TResult>(
            TState state,
            Func<DbContext, TState, CancellationToken, Task<TResult>> operation,
            Func<DbContext, TState, CancellationToken, Task<ExecutionResult<TResult>>>? verifySucceeded,
            CancellationToken cancellationToken = default)
        {
            try
            {
                return await operation(null!, state, cancellationToken);
            }
            catch (TransientTestException)
            {
                return await operation(null!, state, cancellationToken);
            }
        }
    }
}
