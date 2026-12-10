using FluentResults;
using Infrastructure.Persistence.Interceptors;
using Microsoft.Extensions.DependencyInjection;
using NexGen.MediatR.Extensions.Caching.Contracts;

namespace Tests.Infrastructure.Cache.OutputCache;

public class SafeAutoEvictInterceptorTests
{
    [Fact]
    public async Task DispatchEvictionAsync_WhenInvalidatorThrows_DoesNotThrow()
    {
        var invalidator = Substitute.For<IRequestOutputCacheInvalidator>();
        invalidator
            .EvictByTagsAsync(Arg.Any<IEnumerable<string>>(), Arg.Any<CancellationToken>())
            .Returns<Task<Result>>(_ => throw new InvalidOperationException(
                "Unable to evict entities on entity framework database save change."));
        var provider = BuildProvider(invalidator);
        var sut = new SafeAutoEvictInterceptor(provider);

        await sut.DispatchEvictionAsync(["Media"], CancellationToken.None);
    }

    [Fact]
    public async Task DispatchEvictionAsync_ForwardsDistinctNonEmptyTagsToInvalidator()
    {
        var invalidator = Substitute.For<IRequestOutputCacheInvalidator>();
        IEnumerable<string>? captured = null;
        invalidator
            .EvictByTagsAsync(Arg.Do<IEnumerable<string>>(t => captured = t), Arg.Any<CancellationToken>())
            .Returns(Result.Ok());
        var provider = BuildProvider(invalidator);
        var sut = new SafeAutoEvictInterceptor(provider);

        await sut.DispatchEvictionAsync(["Media", "Media", "Product", " "], CancellationToken.None);

        captured.ShouldNotBeNull();
        captured.Distinct(StringComparer.Ordinal).ShouldBe(["Media", "Product"]);
    }

    [Fact]
    public async Task DispatchEvictionAsync_WhenNoInvalidatorRegistered_DoesNotThrow()
    {
        var provider = new ServiceCollection().AddLogging().BuildServiceProvider();
        var sut = new SafeAutoEvictInterceptor(provider);

        await sut.DispatchEvictionAsync(["Media"], CancellationToken.None);
    }

    private static ServiceProvider BuildProvider(IRequestOutputCacheInvalidator invalidator)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(invalidator);
        return services.BuildServiceProvider();
    }
}
