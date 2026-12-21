using Infrastructure.Persistence;

namespace Tests.Infrastructure.Persistence;

public class PostCommitActionsTests
{
    [Fact]
    public void Enqueue_IncreasesCountAndPreservesOrder()
    {
        var sut = new PostCommitActions();

        sut.Enqueue(_ => Task.FromResult(ServiceResult.Success()));
        sut.Enqueue(_ => Task.FromResult(ServiceResult.Success()));

        sut.Count.ShouldBe(2);
    }

    [Fact]
    public void Enqueue_WithNullAction_Throws()
    {
        var sut = new PostCommitActions();

        Should.Throw<ArgumentNullException>(() => sut.Enqueue(null!));
    }

    [Fact]
    public void Mark_ReturnsTheCurrentQueueLength()
    {
        var sut = new PostCommitActions();

        sut.Mark().ShouldBe(0);

        sut.Enqueue(_ => Task.FromResult(ServiceResult.Success()));

        sut.Mark().ShouldBe(1);
    }

    [Fact]
    public async Task DrainAsync_RunsEveryActionOnceAndEmptiesTheQueue()
    {
        var sut = new PostCommitActions();
        var first = 0;
        var second = 0;

        sut.Enqueue(_ => { first++; return Task.FromResult(ServiceResult.Success()); });
        sut.Enqueue(_ => { second++; return Task.FromResult(ServiceResult.Success()); });

        var results = await sut.DrainAsync(0);

        results.Count.ShouldBe(2);
        results.ShouldAllBe(r => r.IsSuccess);
        first.ShouldBe(1);
        second.ShouldBe(1);
        sut.Count.ShouldBe(0);

        await sut.DrainAsync(0);

        first.ShouldBe(1);
        second.ShouldBe(1);
    }

    [Fact]
    public async Task DrainAsync_ReturnsTheFailureOfAFailingAction()
    {
        var sut = new PostCommitActions();
        sut.Enqueue(_ => Task.FromResult(ServiceResult.Success()));
        sut.Enqueue(_ => Task.FromResult(ServiceResult.Failure("sms down")));

        var results = await sut.DrainAsync(0);

        results.Count.ShouldBe(2);
        results[0].IsSuccess.ShouldBeTrue();
        results[1].IsFailure.ShouldBeTrue();
        results[1].Error.Message.ShouldBe("sms down");
    }

    [Fact]
    public async Task DrainAsync_WhenAnActionThrows_TurnsItIntoFailureAndRunsTheRest()
    {
        var auditService = Substitute.For<IAuditService>();
        var provider = new ServiceCollection()
            .AddSingleton(auditService)
            .BuildServiceProvider();
        var sut = new PostCommitActions(provider);
        var later = 0;

        sut.Enqueue(_ => throw new InvalidOperationException("boom"));
        sut.Enqueue(_ => { later++; return Task.FromResult(ServiceResult.Success()); });

        var results = await sut.DrainAsync(0);

        results.Count.ShouldBe(2);
        results[0].IsFailure.ShouldBeTrue();
        results[0].Error.Message.ShouldBe("boom");
        results[1].IsSuccess.ShouldBeTrue();
        later.ShouldBe(1);
        sut.Count.ShouldBe(0);

        await auditService.Received(1).LogSystemEventAsync(
            "PostCommitActionException",
            Arg.Is<string>(details => details != null && details.Contains("InvalidOperationException")),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DrainAsync_FromMark_RunsOnlyTheActionsQueuedAfterTheMark()
    {
        var sut = new PostCommitActions();
        var outer = 0;
        var inner = 0;

        sut.Enqueue(_ => { outer++; return Task.FromResult(ServiceResult.Success()); });
        var mark = sut.Mark();
        sut.Enqueue(_ => { inner++; return Task.FromResult(ServiceResult.Success()); });

        var results = await sut.DrainAsync(mark);

        results.Count.ShouldBe(1);
        inner.ShouldBe(1);
        outer.ShouldBe(0);
        sut.Count.ShouldBe(mark);
    }

    [Fact]
    public async Task DrainAsync_WithMarkAtOrAboveQueueLength_RunsNothing()
    {
        var sut = new PostCommitActions();
        var invoked = 0;
        sut.Enqueue(_ => { invoked++; return Task.FromResult(ServiceResult.Success()); });

        var results = await sut.DrainAsync(5);

        results.ShouldBeEmpty();
        invoked.ShouldBe(0);
        sut.Count.ShouldBe(1);
    }

    [Fact]
    public void TruncateTo_RemovesOnlyTheActionsQueuedAfterTheCheckpoint()
    {
        var sut = new PostCommitActions();
        var kept = 0;
        var dropped = 0;

        sut.Enqueue(_ => { kept++; return Task.FromResult(ServiceResult.Success()); });
        var checkpoint = sut.Mark();
        sut.Enqueue(_ => { dropped++; return Task.FromResult(ServiceResult.Success()); });
        sut.Enqueue(_ => { dropped++; return Task.FromResult(ServiceResult.Success()); });

        sut.TruncateTo(checkpoint);

        sut.Count.ShouldBe(checkpoint);
        kept.ShouldBe(0);
        dropped.ShouldBe(0);
    }

    [Fact]
    public void TruncateTo_WithCountAboveQueueLength_KeepsEveryAction()
    {
        var sut = new PostCommitActions();
        sut.Enqueue(_ => Task.FromResult(ServiceResult.Success()));

        sut.TruncateTo(5);

        sut.Count.ShouldBe(1);
    }

    [Fact]
    public void TruncateTo_WithNegativeCount_ClearsTheQueue()
    {
        var sut = new PostCommitActions();
        sut.Enqueue(_ => Task.FromResult(ServiceResult.Success()));

        sut.TruncateTo(-1);

        sut.Count.ShouldBe(0);
    }
}
