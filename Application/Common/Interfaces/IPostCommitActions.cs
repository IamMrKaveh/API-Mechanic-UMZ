namespace Application.Common.Interfaces;

public interface IPostCommitActions
{
    int Count { get; }

    int Mark();

    void Enqueue(Func<CancellationToken, Task<ServiceResult>> action);

    Task<IReadOnlyList<ServiceResult>> DrainAsync(int fromIndex, CancellationToken ct = default);

    void TruncateTo(int mark);
}
