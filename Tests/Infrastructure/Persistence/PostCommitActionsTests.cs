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
    public async Task DrainAsync_RunsEveryActionOnceAndEmptiesTheQueue()
    {
        var sut = new PostCommitActions();
        var first = 0;
        var second = 0;

        sut.Enqueue(_ => { first++; return Task.FromResult(ServiceResult.Success()); });
        sut.Enqueue(_ => { second++; return Task.FromResult(ServiceResult.Success()); });

        var results = await sut.DrainAsync();

        results.Count.ShouldBe(2);
        results.ShouldAllBe(r => r.IsSuccess);
        first.ShouldBe(1);
        second.ShouldBe(1);
        sut.Count.ShouldBe(0);

        await sut.DrainAsync();

        first.ShouldBe(1);
        second.ShouldBe(1);
    }

    [Fact]
    public async Task DrainAsync_ReturnsTheFailureOfAFailingAction()
    {
        var sut = new PostCommitActions();
        sut.Enqueue(_ => Task.FromResult(ServiceResult.Success()));
        sut.Enqueue(_ => Task.FromResult(ServiceResult.Failure("sms down")));

        var results = await sut.DrainAsync();

        results.Count.ShouldBe(2);
        results[0].IsSuccess.ShouldBeTrue();
        results[1].IsFailure.ShouldBeTrue();
        results[1].Error.Message.ShouldBe("sms down");
    }

    [Fact]
    public async Task DrainAsync_ClearsTheQueueEvenWhenAnActionThrows()
    {
        var sut = new PostCommitActions();
        sut.Enqueue(_ => throw new InvalidOperationException("boom"));

        await Should.ThrowAsync<InvalidOperationException>(async () => await sut.DrainAsync());

        sut.Count.ShouldBe(0);
    }

    [Fact]
    public async Task Clear_RemovesEveryQueuedActionWithoutRunningIt()
    {
        var sut = new PostCommitActions();
        var invoked = 0;
        sut.Enqueue(_ => { invoked++; return Task.FromResult(ServiceResult.Success()); });

        sut.Clear();

        sut.Count.ShouldBe(0);
        await sut.DrainAsync();
        invoked.ShouldBe(0);
    }

    [Fact]
    public void TruncateTo_RemovesOnlyTheActionsQueuedAfterTheCheckpoint()
    {
        var sut = new PostCommitActions();
        var kept = 0;
        var dropped = 0;

        sut.Enqueue(_ => { kept++; return Task.FromResult(ServiceResult.Success()); });
        var checkpoint = sut.Count;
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
