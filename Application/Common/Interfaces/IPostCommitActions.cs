namespace Application.Common.Interfaces;

public interface IPostCommitActions
{
    int Count { get; }

    void Enqueue(Func<CancellationToken, Task<ServiceResult>> action);

    Task<IReadOnlyList<ServiceResult>> DrainAsync(CancellationToken ct = default);

    void TruncateTo(int count);

    void Clear();
}
