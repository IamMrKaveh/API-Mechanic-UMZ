using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore.Diagnostics;
using NexGen.MediatR.Extensions.Caching.Contracts;
using NexGen.MediatR.Extensions.Caching.Eviction;

namespace Infrastructure.Persistence.Interceptors;

/// <summary>
/// EF Core save interceptor that evicts MediatR output-cache entries tagged
/// with the CLR type names of the entities changed by <c>SaveChanges</c>
/// (the same contract as the NexGen auto-evict interceptor).
/// Unlike the library interceptor, eviction failures are logged and
/// swallowed: a cache eviction problem (for example a concurrent tag-index
/// update in the memory cache) must never fail a successful database save.
/// Stale entries then simply expire by their TTL.
/// Pending tags are keyed by the <see cref="DbContext"/> instance because
/// EF does not flow <see cref="AsyncLocal{T}"/> values from the
/// SavingChanges interceptor invocation back to SavedChanges.
/// </summary>
public sealed class SafeAutoEvictInterceptor(IServiceProvider serviceProvider) : SaveChangesInterceptor
{
    private static readonly ConditionalWeakTable<DbContext, HashSet<string>> PendingTagsByContext = new();

    public override InterceptionResult<int> SavingChanges(
        DbContextEventData eventData,
        InterceptionResult<int> result)
    {
        CaptureTags(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        CaptureTags(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        DispatchPendingTagsAsync(eventData.Context).GetAwaiter().GetResult();
        return result;
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        await DispatchPendingTagsAsync(eventData.Context);
        return result;
    }

    private static void CaptureTags(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        var tags = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in context.ChangeTracker.Entries())
        {
            if (entry.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            {
                tags.Add(entry.Metadata.ClrType.Name);
            }
        }

        if (tags.Count > 0)
        {
            PendingTagsByContext.Remove(context);
            PendingTagsByContext.Add(context, tags);
        }
        else
        {
            PendingTagsByContext.Remove(context);
        }
    }

    private async Task DispatchPendingTagsAsync(DbContext? context)
    {
        if (context is null)
        {
            return;
        }

        HashSet<string>? tags = null;
        PendingTagsByContext.TryGetValue(context, out tags);
        PendingTagsByContext.Remove(context);

        if (tags is null || tags.Count == 0)
        {
            return;
        }

        await DispatchEvictionAsync(tags, CancellationToken.None);
    }

    /// <summary>
    /// Evicts the given cache tags through the registered eviction dispatcher
    /// (or invalidator as fallback). Never throws: failures are logged as
    /// warnings because a stale cache entry is preferable to a failed save.
    /// </summary>
    public async Task DispatchEvictionAsync(IEnumerable<string> tags, CancellationToken ct = default)
    {
        var tagList = tags
            .Where(t => !string.IsNullOrWhiteSpace(t))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (tagList.Count == 0)
        {
            return;
        }

        try
        {
            // The interceptor instance (created from the AddDbContext factory's
            // service provider) can outlive the scope it was created in, so
            // always resolve through a fresh scope; creating one from the
            // captured provider is safe even after that scope has ended.
            using var scope = serviceProvider.GetService<IServiceScopeFactory>()?.CreateScope();
            var scopedProvider = scope?.ServiceProvider ?? serviceProvider;

            var dispatcher = scopedProvider.GetService<RequestOutputCacheEvictionDispatcher>();
            if (dispatcher is null)
            {
                var invalidator = scopedProvider.GetService<IRequestOutputCacheInvalidator>();
                if (invalidator is not null)
                {
                    dispatcher = new RequestOutputCacheEvictionDispatcher(invalidator, scopedProvider);
                }
            }

            if (dispatcher is null)
            {
                LogWarning(null, tagList, "no eviction dispatcher/invalidator is registered");
                return;
            }

            var dispatchResult = await dispatcher.DispatchAsync(tagList, ct);
            if (dispatchResult.IsFailed)
            {
                LogWarning(null, tagList, dispatchResult.Errors.FirstOrDefault()?.Message);
            }
        }
        catch (Exception ex)
        {
            LogWarning(ex, tagList, null);
        }
    }

    private void LogWarning(Exception? exception, IReadOnlyCollection<string> tags, string? failureMessage)
    {
        ILogger<SafeAutoEvictInterceptor>? logger;
        try
        {
            logger = serviceProvider.GetService<ILogger<SafeAutoEvictInterceptor>>();
        }
        catch
        {
            // The captured provider may belong to an already-disposed scope;
            // logging must never throw back into the save path.
            return;
        }

        if (logger is null)
        {
            return;
        }

        if (exception is not null)
        {
            logger.LogWarning(
                exception,
                "Output-cache auto-eviction failed for tags {Tags}; entries will expire by TTL.",
                string.Join(",", tags));
        }
        else
        {
            logger.LogWarning(
                "Output-cache auto-eviction returned failure for tags {Tags}: {FailureMessage}; entries will expire by TTL.",
                string.Join(",", tags),
                failureMessage);
        }
    }
}
