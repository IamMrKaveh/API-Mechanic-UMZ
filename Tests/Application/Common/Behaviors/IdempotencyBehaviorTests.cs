using Application.Cache.Contracts;
using Application.Common.Behaviors;
using Application.Common.Exceptions;
using Application.Common.Interfaces;
using SharedContracts.FeatureManagement;

namespace Tests.Application.Common.Behaviors;

public class IdempotencyBehaviorTests
{
    private readonly IIdempotencyService _idempotency = Substitute.For<IIdempotencyService>(); private readonly IDistributedLock _lock = Substitute.For<IDistributedLock>(); private readonly IFeatureManager _features = Substitute.For<IFeatureManager>(); private readonly ILogger<IdempotencyBehavior<IdempotentTestCommand, TestResponse>> _logger = Substitute.For<ILogger<IdempotencyBehavior<IdempotentTestCommand, TestResponse>>>();


    [Fact]
    public async Task Handle_WhenPreviouslyProcessed_ReturnsCachedResultAndSkipsNext()
    {
        var key = Guid.NewGuid();
        var request = new IdempotentTestCommand(key);
        var cached = new TestResponse("cached");

        _idempotency.GetResultAsync(key, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<string?>(JsonSerializer.Serialize(cached)));

        var sut = new IdempotencyBehavior<IdempotentTestCommand, TestResponse>(
            _idempotency, _lock, _features, _logger);

        var invoked = false;

        var result = await sut.Handle(
            request,
            _ =>
            {
                invoked = true;
                return Task.FromResult(new TestResponse("fresh"));
            },
            CancellationToken.None);

        invoked.ShouldBeFalse();
        result.Value.ShouldBe("cached");
        await _features.DidNotReceiveWithAnyArgs().IsEnabledAsync(default!);
    }

    [Fact]
    public async Task Handle_WhenNotCachedAndLockDisabled_CallsNextAndMarksProcessed()
    {
        var key = Guid.NewGuid();
        var request = new IdempotentTestCommand(key);

        _idempotency.GetResultAsync(key, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<string?>(null));

        _features.IsEnabledAsync(FeatureFlags.IdempotencyDistributedLockEnabled)
            .Returns(false);

        var sut = new IdempotencyBehavior<IdempotentTestCommand, TestResponse>(
            _idempotency, _lock, _features, _logger);

        var result = await sut.Handle(
            request,
            _ => Task.FromResult(new TestResponse("fresh")),
            CancellationToken.None);

        result.Value.ShouldBe("fresh");
        await _idempotency.Received(1).MarkAsProcessedAsync(
            key,
            Arg.Is<string>(s => s!.Contains("fresh")),
            Arg.Any<CancellationToken>());
        await _lock.DidNotReceiveWithAnyArgs().AcquireAsync(default!, default, default);
    }

    [Fact]
    public async Task Handle_WhenLockEnabledAndAcquired_CallsNextAndMarksProcessed()
    {
        var key = Guid.NewGuid();
        var request = new IdempotentTestCommand(key);

        _idempotency.GetResultAsync(key, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<string?>(null));

        _features.IsEnabledAsync(FeatureFlags.IdempotencyDistributedLockEnabled)
            .Returns(true);

        var handle = Substitute.For<ILockHandle>();
        handle.IsAcquired.Returns(true);

        _lock.AcquireAsync(
                Arg.Is<string>(k => k!.Contains(key.ToString("N"))),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ILockHandle?>(handle));

        var sut = new IdempotencyBehavior<IdempotentTestCommand, TestResponse>(
            _idempotency, _lock, _features, _logger);

        var result = await sut.Handle(
            request,
            _ => Task.FromResult(new TestResponse("fresh-locked")),
            CancellationToken.None);

        result.Value.ShouldBe("fresh-locked");
        await _idempotency.Received(1).MarkAsProcessedAsync(
            key,
            Arg.Is<string>(s => s!.Contains("fresh-locked")),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenLockEnabledAndAcquiredButRecheckReturnsCached_ReturnsCachedAndSkipsNext()
    {
        var key = Guid.NewGuid();
        var request = new IdempotentTestCommand(key);
        var cached = new TestResponse("recheck-cached");

        var getResultCalls = 0;
        _idempotency.GetResultAsync(key, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                getResultCalls++;
                return Task.FromResult<string?>(
                    getResultCalls == 1 ? null : JsonSerializer.Serialize(cached));
            });

        _features.IsEnabledAsync(FeatureFlags.IdempotencyDistributedLockEnabled)
            .Returns(true);

        var handle = Substitute.For<ILockHandle>();
        handle.IsAcquired.Returns(true);

        _lock.AcquireAsync(
                Arg.Any<string>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ILockHandle?>(handle));

        var sut = new IdempotencyBehavior<IdempotentTestCommand, TestResponse>(
            _idempotency, _lock, _features, _logger);

        var invoked = false;

        var result = await sut.Handle(
            request,
            _ =>
            {
                invoked = true;
                return Task.FromResult(new TestResponse("fresh"));
            },
            CancellationToken.None);

        invoked.ShouldBeFalse();
        result.Value.ShouldBe("recheck-cached");
        await _idempotency.DidNotReceiveWithAnyArgs().MarkAsProcessedAsync(default, default!, default);
    }

    [Fact]
    public async Task Handle_WhenLockEnabledAndNotAcquiredAndNoContentionResult_ThrowsConcurrencyException()
    {
        var key = Guid.NewGuid();
        var request = new IdempotentTestCommand(key);

        _idempotency.GetResultAsync(key, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<string?>(null));

        _features.IsEnabledAsync(FeatureFlags.IdempotencyDistributedLockEnabled)
            .Returns(true);

        var handle = Substitute.For<ILockHandle>();
        handle.IsAcquired.Returns(false);

        _lock.AcquireAsync(
                Arg.Any<string>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ILockHandle?>(handle));

        var sut = new IdempotencyBehavior<IdempotentTestCommand, TestResponse>(
            _idempotency, _lock, _features, _logger);

        await Should.ThrowAsync<ConcurrencyException>(async () =>
            await sut.Handle(
                request,
                _ => Task.FromResult(new TestResponse("fresh")),
                CancellationToken.None));
    }

    [Fact]
    public async Task Handle_WhenLockEnabledAndNotAcquiredButContentionYieldsResult_ReturnsContentionResult()
    {
        var key = Guid.NewGuid();
        var request = new IdempotentTestCommand(key);
        var cached = new TestResponse("contention-cached");

        var getResultCalls = 0;
        _idempotency.GetResultAsync(key, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                getResultCalls++;
                return Task.FromResult<string?>(
                    getResultCalls >= 2 ? JsonSerializer.Serialize(cached) : null);
            });

        _features.IsEnabledAsync(FeatureFlags.IdempotencyDistributedLockEnabled)
            .Returns(true);

        var handle = Substitute.For<ILockHandle>();
        handle.IsAcquired.Returns(false);

        _lock.AcquireAsync(
                Arg.Any<string>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<ILockHandle?>(handle));

        var sut = new IdempotencyBehavior<IdempotentTestCommand, TestResponse>(
            _idempotency, _lock, _features, _logger);

        var result = await sut.Handle(
            request,
            _ => Task.FromResult(new TestResponse("fresh")),
            CancellationToken.None);

        result.Value.ShouldBe("contention-cached");
    }

    [Fact]
    public async Task Handle_WhenTheLockServiceFails_ServesTheRequestWithoutTheLock()
    {
        var key = Guid.NewGuid();
        var request = new IdempotentTestCommand(key);

        _idempotency.GetResultAsync(key, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<string?>(null));

        _features.IsEnabledAsync(FeatureFlags.IdempotencyDistributedLockEnabled)
            .Returns(true);

        _lock.AcquireAsync(
                Arg.Any<string>(),
                Arg.Any<TimeSpan>(),
                Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("lock service is down"));

        var sut = new IdempotencyBehavior<IdempotentTestCommand, TestResponse>(
            _idempotency, _lock, _features, _logger);

        var result = await sut.Handle(
            request,
            _ => Task.FromResult(new TestResponse("served-anyway")),
            CancellationToken.None);

        result.Value.ShouldBe("served-anyway");
        await _idempotency.Received(1).MarkAsProcessedAsync(
            key,
            Arg.Is<string>(s => s!.Contains("served-anyway")),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_WhenTheLockIsDisabledByTheKillSwitch_ServesTheRequestWithoutTheLock()
    {
        var key = Guid.NewGuid();
        var request = new IdempotentTestCommand(key);

        _idempotency.GetResultAsync(key, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<string?>(null));

        _features.IsEnabledAsync(FeatureFlags.IdempotencyDistributedLockEnabled)
            .Returns(false);

        var sut = new IdempotencyBehavior<IdempotentTestCommand, TestResponse>(
            _idempotency, _lock, _features, _logger);

        var result = await sut.Handle(
            request,
            _ => Task.FromResult(new TestResponse("served")),
            CancellationToken.None);

        result.Value.ShouldBe("served");
        await _lock.DidNotReceiveWithAnyArgs().AcquireAsync(default!, default, default);
    }

    [Theory]
    [InlineData(ErrorType.ExternalService)]
    [InlineData(ErrorType.Infrastructure)]
    [InlineData(ErrorType.Unexpected)]
    [InlineData(ErrorType.RateLimitExceeded)]
    public async Task Handle_WhenServiceResultIsTransient_DoesNotCache(ErrorType errorType)
    {
        var idempotency = Substitute.For<IIdempotencyService>();
        idempotency.GetResultAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<string?>(null));
        var features = Substitute.For<IFeatureManager>();
        features.IsEnabledAsync(FeatureFlags.IdempotencyDistributedLockEnabled).Returns(false);
        var sut = new IdempotencyBehavior<IdempotentServiceResultCommand, ServiceResult<string>>(
            idempotency,
            Substitute.For<IDistributedLock>(),
            features,
            Substitute.For<ILogger<IdempotencyBehavior<IdempotentServiceResultCommand, ServiceResult<string>>>>());
        var request = new IdempotentServiceResultCommand(Guid.NewGuid());

        var result = await sut.Handle(
            request,
            _ => Task.FromResult(ServiceResult<string>.Failure("temporary", errorType)),
            CancellationToken.None);

        result.Error.Type.ShouldBe(errorType);
        await idempotency.DidNotReceiveWithAnyArgs().MarkAsProcessedAsync(default, default!, default);
    }

    [Fact]
    public async Task Handle_WhenServiceResultIsConcurrencyConflict_DoesNotCache()
    {
        var idempotency = Substitute.For<IIdempotencyService>();
        idempotency.GetResultAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<string?>(null));
        var features = Substitute.For<IFeatureManager>();
        features.IsEnabledAsync(FeatureFlags.IdempotencyDistributedLockEnabled).Returns(false);
        var sut = new IdempotencyBehavior<IdempotentServiceResultCommand, ServiceResult<string>>(
            idempotency,
            Substitute.For<IDistributedLock>(),
            features,
            Substitute.For<ILogger<IdempotencyBehavior<IdempotentServiceResultCommand, ServiceResult<string>>>>());

        await sut.Handle(
            new IdempotentServiceResultCommand(Guid.NewGuid()),
            _ => Task.FromResult(ServiceResult<string>.Failure(
                Error.Conflict(ErrorCode.ConcurrencyConflict, "concurrent"))),
            CancellationToken.None);

        await idempotency.DidNotReceiveWithAnyArgs().MarkAsProcessedAsync(default, default!, default);
    }

    [Fact]
    public async Task Handle_WhenNextThrowsConcurrencyException_DoesNotCache()
    {
        var idempotency = Substitute.For<IIdempotencyService>();
        idempotency.GetResultAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<string?>(null));
        var features = Substitute.For<IFeatureManager>();
        features.IsEnabledAsync(FeatureFlags.IdempotencyDistributedLockEnabled).Returns(false);
        var sut = new IdempotencyBehavior<IdempotentServiceResultCommand, ServiceResult<string>>(
            idempotency,
            Substitute.For<IDistributedLock>(),
            features,
            Substitute.For<ILogger<IdempotencyBehavior<IdempotentServiceResultCommand, ServiceResult<string>>>>());

        await Should.ThrowAsync<ConcurrencyException>(() => sut.Handle(
            new IdempotentServiceResultCommand(Guid.NewGuid()),
            _ => Task.FromException<ServiceResult<string>>(new ConcurrencyException("concurrent")),
            CancellationToken.None));

        await idempotency.DidNotReceiveWithAnyArgs().MarkAsProcessedAsync(default, default!, default);
    }

    [Fact]
    public async Task Handle_WhenPermanentFailureIsCached_ReturnsSameFailureWithoutInvokingNextAgain()
    {
        var idempotency = Substitute.For<IIdempotencyService>();
        idempotency.GetResultAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<string?>(null));
        var features = Substitute.For<IFeatureManager>();
        features.IsEnabledAsync(FeatureFlags.IdempotencyDistributedLockEnabled).Returns(false);
        var sut = new IdempotencyBehavior<IdempotentServiceResultCommand, ServiceResult<string>>(
            idempotency,
            Substitute.For<IDistributedLock>(),
            features,
            Substitute.For<ILogger<IdempotencyBehavior<IdempotentServiceResultCommand, ServiceResult<string>>>>());
        var request = new IdempotentServiceResultCommand(Guid.NewGuid());
        string? payload = null;
        idempotency.MarkAsProcessedAsync(request.IdempotencyKey, Arg.Do<string>(value => payload = value), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        idempotency.GetResultAsync(request.IdempotencyKey, Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult<string?>(payload));
        var invocations = 0;

        Task<ServiceResult<string>> Next(CancellationToken _)
        {
            invocations++;
            return Task.FromResult(ServiceResult<string>.Failure("declined", ErrorType.BusinessRule));
        }

        var first = await sut.Handle(request, Next, CancellationToken.None);
        var second = await sut.Handle(request, Next, CancellationToken.None);

        invocations.ShouldBe(1);
        first.Error.Type.ShouldBe(ErrorType.BusinessRule);
        second.Error.Type.ShouldBe(ErrorType.BusinessRule);
        second.Error.Message.ShouldBe("declined");
    }

    [Fact]
    public async Task Handle_WhenSuccessfulServiceResultIsCached_RoundTripsValue()
    {
        var idempotency = Substitute.For<IIdempotencyService>();
        idempotency.GetResultAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<string?>(null));
        var features = Substitute.For<IFeatureManager>();
        features.IsEnabledAsync(FeatureFlags.IdempotencyDistributedLockEnabled).Returns(false);
        var sut = new IdempotencyBehavior<IdempotentServiceResultCommand, ServiceResult<string>>(
            idempotency,
            Substitute.For<IDistributedLock>(),
            features,
            Substitute.For<ILogger<IdempotencyBehavior<IdempotentServiceResultCommand, ServiceResult<string>>>>());
        var request = new IdempotentServiceResultCommand(Guid.NewGuid());
        string? payload = null;
        idempotency.MarkAsProcessedAsync(request.IdempotencyKey, Arg.Do<string>(value => payload = value), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        idempotency.GetResultAsync(request.IdempotencyKey, Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult<string?>(payload));

        await sut.Handle(request, _ => Task.FromResult(ServiceResult<string>.Success("paid")), CancellationToken.None);
        var cached = await sut.Handle(
            request,
            _ => Task.FromResult(ServiceResult<string>.Success("duplicate")),
            CancellationToken.None);

        cached.Value.ShouldBe("paid");
    }

    public sealed record IdempotentServiceResultCommand(Guid IdempotencyKey)
        : IRequest<ServiceResult<string>>, IIdempotentCommand;

    public sealed record IdempotentTestCommand(Guid IdempotencyKey)
        : IRequest<TestResponse>, IIdempotentCommand;


    public sealed class TestResponse
    {
        public TestResponse()
        { }

        public TestResponse(string value) => Value = value;

        public string Value { get; set; } = string.Empty;
    }
}
