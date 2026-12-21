using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Infrastructure.Persistence;

public sealed class UnitOfWork(
    DBContext context,
    IPostCommitActions postCommitActions,
    ILogger<UnitOfWork> logger,
    Func<DBContext, IExecutionStrategy>? executionStrategyFactory = null) : IUnitOfWork
{
    private bool disposed;

    public bool IsInTransaction => context.Database.CurrentTransaction is not null;

    public async Task SaveChangesAsync(CancellationToken ct = default)
    {
        ThrowIfDisposed();
        await context.SaveChangesAsync(ct);
    }

    public async Task<T> ExecuteStrategyAsync<T>(
        Func<CancellationToken, Task<T>> operation,
        CancellationToken ct = default)
        => await ExecuteTransactionAsync(operation, _ => true, ct);

    public async Task<T> ExecuteTransactionAsync<T>(
        Func<CancellationToken, Task<T>> operation,
        Func<T, bool> shouldCommit,
        CancellationToken ct = default)
    {
        ThrowIfDisposed();

        if (context.Database.CurrentTransaction is not null)
        {
            // A transaction is already running: the operation joins it through a
            // savepoint, so a failure inside it rolls back only its own writes.
            return await ExecuteInSavepointAsync(operation, shouldCommit, ct);
        }

        var strategy = executionStrategyFactory?.Invoke(context) ?? context.Database.CreateExecutionStrategy();
        var mark = postCommitActions.Mark();

        return await strategy.ExecuteAsync(async () =>
        {
            postCommitActions.TruncateTo(mark);

            await using IDbContextTransaction efTransaction = await context.Database.BeginTransactionAsync(ct);
            try
            {
                var result = await operation(ct);

                if (!shouldCommit(result))
                {
                    logger.LogWarning(
                        "Transaction rolled back because the operation reported a rejected result.");
                    postCommitActions.TruncateTo(mark);
                    await efTransaction.RollbackAsync(CancellationToken.None);
                    context.ChangeTracker.Clear();
                    return result;
                }

                await efTransaction.CommitAsync(ct);
                return result;
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Transaction rolled back due to exception.");
                postCommitActions.TruncateTo(mark);
                await efTransaction.RollbackAsync(CancellationToken.None);
                context.ChangeTracker.Clear();
                throw;
            }
        });
    }

    private async Task<T> ExecuteInSavepointAsync<T>(
        Func<CancellationToken, Task<T>> operation,
        Func<T, bool> shouldCommit,
        CancellationToken ct)
    {
        var mark = postCommitActions.Mark();

        if (!context.Database.SupportsSavepoints())
        {
            logger.LogWarning(
                "The ambient transaction does not support savepoints; the operation joins it directly, so a rejected result cannot be rolled back and only its queued post-commit actions are dropped.");

            try
            {
                var directResult = await operation(ct);

                if (!shouldCommit(directResult))
                    postCommitActions.TruncateTo(mark);

                return directResult;
            }
            catch
            {
                postCommitActions.TruncateTo(mark);
                throw;
            }
        }

        var savepoint = $"sp_{Guid.NewGuid():N}";

        await context.Database.CreateSavepointAsync(savepoint, ct);

        try
        {
            var result = await operation(ct);

            if (shouldCommit(result))
                return result;

            logger.LogWarning(
                "Operation reported a rejected result inside an ambient transaction; rolling back to savepoint {Savepoint}.",
                savepoint);

            await context.Database.RollbackToSavepointAsync(savepoint, ct);
            postCommitActions.TruncateTo(mark);
            return result;
        }
        catch
        {
            logger.LogWarning(
                "Operation failed inside an ambient transaction; rolling back to savepoint {Savepoint}.",
                savepoint);

            await context.Database.RollbackToSavepointAsync(savepoint, ct);
            postCommitActions.TruncateTo(mark);
            throw;
        }
    }

    public void Dispose()
    {
        if (disposed) return;
        context.Dispose();
        disposed = true;
        GC.SuppressFinalize(this);
    }

    public async ValueTask DisposeAsync()
    {
        if (disposed) return;
        await context.DisposeAsync();
        disposed = true;
        GC.SuppressFinalize(this);
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(disposed, nameof(UnitOfWork));
}
