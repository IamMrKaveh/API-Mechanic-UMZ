namespace Infrastructure.Persistence;

public sealed class PostCommitActions : IPostCommitActions
{
    private readonly List<Func<CancellationToken, Task<ServiceResult>>> _actions = [];

    public int Count => _actions.Count;

    public void Enqueue(Func<CancellationToken, Task<ServiceResult>> action)
    {
        ArgumentNullException.ThrowIfNull(action);
        _actions.Add(action);
    }

    public async Task<IReadOnlyList<ServiceResult>> DrainAsync(CancellationToken ct = default)
    {
        var pending = _actions.ToArray();
        _actions.Clear();

        var results = new List<ServiceResult>(pending.Length);

        foreach (var action in pending)
            results.Add(await action(ct));

        return results;
    }

    public void TruncateTo(int count)
    {
        if (count < 0)
            count = 0;

        if (count >= _actions.Count)
            return;

        _actions.RemoveRange(count, _actions.Count - count);
    }

    public void Clear() => _actions.Clear();
}
