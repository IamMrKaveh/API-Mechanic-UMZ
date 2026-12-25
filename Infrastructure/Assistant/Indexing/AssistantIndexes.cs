using Application.Assistant.Contracts;

namespace Infrastructure.Assistant.Indexing;

public sealed class ElasticsearchAssistantIndex(ElasticsearchClient client) : IAssistantIndex
{
    public const string IndexName = "assistant_knowledge_v1";

    public bool IsAvailable => true;

    public async Task IndexAsync(AssistantIndexDocument document, CancellationToken ct = default)
    {
        var response = await client.IndexAsync(
            document,
            i => i.Index(IndexName).Id(document.Id),
            ct);

        if (!response.IsValidResponse)
            throw new InvalidOperationException($"Assistant index request failed: {response.DebugInformation}");
    }

    public async Task RemoveAsync(Guid sourceId, CancellationToken ct = default)
    {
        await client.DeleteAsync(IndexName, $"article:{sourceId}", ct);
    }

    public async Task<IReadOnlyList<AssistantIndexHit>> SearchAsync(
        string query,
        float[]? embedding,
        int limit,
        CancellationToken ct = default)
    {
        var take = limit < 1 ? 5 : Math.Min(limit, 50);
        var size = Math.Min(Math.Max(take * 4, take), 200);

        var response = await client.SearchAsync<AssistantIndexDocument>(s => s
            .Indices(IndexName)
            .Size(size)
            .Query(q =>
            {
                if (string.IsNullOrWhiteSpace(query))
                {
                    q.MatchAll(new MatchAllQuery());
                }
                else
                {
                    q.MultiMatch(mm => mm
                        .Fields(new[] { "title", "content" })
                        .Query(query)
                        .Fuzziness(new Fuzziness("AUTO")));
                }
            }),
            ct);

        if (!response.IsValidResponse)
            throw new InvalidOperationException($"Assistant search request failed: {response.DebugInformation}");

        var documents = response.Documents.ToList();
        if (embedding is { Length: > 0 })
            documents = documents.OrderByDescending(d => CosineSimilarity(embedding, d.Embedding)).ToList();

        return documents
            .Take(take)
            .Select(d => new AssistantIndexHit(d.SourceType, d.SourceId, d.Title, d.Content, d.Url))
            .ToList();
    }

    private static double CosineSimilarity(float[] query, float[]? document)
    {
        if (document is null || document.Length == 0 || document.Length != query.Length)
            return double.NegativeInfinity;

        double dot = 0;
        double queryNorm = 0;
        double documentNorm = 0;
        for (var i = 0; i < query.Length; i++)
        {
            dot += query[i] * document[i];
            queryNorm += query[i] * query[i];
            documentNorm += document[i] * document[i];
        }

        if (queryNorm <= 0 || documentNorm <= 0)
            return double.NegativeInfinity;

        return dot / (Math.Sqrt(queryNorm) * Math.Sqrt(documentNorm));
    }
}

public sealed class NullAssistantIndex : IAssistantIndex
{
    public bool IsAvailable => false;

    public Task IndexAsync(AssistantIndexDocument document, CancellationToken ct = default)
        => Task.CompletedTask;

    public Task RemoveAsync(Guid sourceId, CancellationToken ct = default)
        => Task.CompletedTask;

    public Task<IReadOnlyList<AssistantIndexHit>> SearchAsync(
        string query,
        float[]? embedding,
        int limit,
        CancellationToken ct = default)
        => Task.FromResult<IReadOnlyList<AssistantIndexHit>>([]);
}
