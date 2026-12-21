namespace Infrastructure.Persistence;

public sealed class PostCommitActions(IServiceProvider? serviceProvider = null) : IPostCommitActions
{
    private readonly List<Func<CancellationToken, Task<ServiceResult>>> _actions = [];

    public int Count => _actions.Count;

    public int Mark() => _actions.Count;

    public void Enqueue(Func<CancellationToken, Task<ServiceResult>> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        _actions.Add(action);
    }

    public async Task<IReadOnlyList<ServiceResult>> DrainAsync(int fromIndex, CancellationToken ct = default)
    {
        if (fromIndex < 0)
            fromIndex = 0;

        if (fromIndex >= _actions.Count)
            return [];

        var pending = _actions.GetRange(fromIndex, _actions.Count - fromIndex).ToArray();
        _actions.RemoveRange(fromIndex, _actions.Count - fromIndex);

        var results = new List<ServiceResult>(pending.Length);

        foreach (var action in pending)
        {
            try
            {
                results.Add(await action(ct));
            }
            catch (Exception ex)
            {
                await LogActionExceptionAsync(ex, ct);
                results.Add(ServiceResult.Failure(ex.Message));
            }
        }

        return results;
    }

    public void TruncateTo(int mark)
    {
        if (mark < 0)
            mark = 0;

        if (mark >= _actions.Count)
            return;

        _actions.RemoveRange(mark, _actions.Count - mark);
    }

    private async Task LogActionExceptionAsync(Exception exception, CancellationToken ct)
    {
        var auditService = serviceProvider?.GetService<IAuditService>();
        if (auditService is null)
            return;

        await auditService.LogSystemEventAsync(
            "PostCommitActionException",
            $"A queued post-commit action threw {exception.GetType().Name}: {exception.Message}",
            ct);
    }
}
