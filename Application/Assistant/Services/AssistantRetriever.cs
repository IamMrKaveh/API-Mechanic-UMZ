using Application.Assistant.Contracts;
using Application.Assistant.Features.Shared;
using Application.Assistant.Options;
using Domain.Assistant.Aggregates;
using Domain.Assistant.Interfaces;
using Microsoft.Extensions.Options;

namespace Application.Assistant.Services;

public sealed class AssistantRetriever(
    IAssistantIndex index,
    IEmbeddingService embeddingService,
    IKnowledgeArticleRepository articleRepository,
    IAssistantProductQueryService productQueryService,
    IOptions<AssistantOptions> options) : IAssistantRetriever
{
    private const int SnippetLength = 300;
    private readonly AssistantOptions _options = options.Value;

    public async Task<IReadOnlyList<AssistantSourceDto>> RetrieveAsync(
        string query,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(query))
            return [];

        var limit = _options.RetrievalLimit <= 0 ? 5 : _options.RetrievalLimit;
        var embedding = await TryEmbedAsync(query, ct);

        if (index.IsAvailable)
        {
            try
            {
                var hits = await index.SearchAsync(query, embedding, limit, ct);
                if (hits.Count > 0)
                    return hits.Take(limit).Select(ToSource).ToList();
            }
            catch
            {
                return await KeywordFallbackAsync(query, limit, ct);
            }
        }

        return await KeywordFallbackAsync(query, limit, ct);
    }

    public async Task IndexArticleAsync(KnowledgeArticle article, CancellationToken ct)
    {
        if (!index.IsAvailable)
            return;

        try
        {
            if (!article.IsPublished)
            {
                await index.RemoveAsync(article.Id.Value, ct);
                return;
            }

            var embedding = await TryEmbedAsync($"{article.Title}\n{article.Content}", ct);
            await index.IndexAsync(
                new AssistantIndexDocument
                {
                    Id = $"article:{article.Id.Value}",
                    SourceType = "article",
                    SourceId = article.Id.Value,
                    Title = article.Title,
                    Content = article.Content,
                    Url = null,
                    Embedding = embedding,
                    UpdatedAt = article.UpdatedAt
                },
                ct);
        }
        catch
        {
        }
    }

    public async Task RemoveArticleAsync(Guid articleId, CancellationToken ct)
    {
        if (!index.IsAvailable)
            return;

        try
        {
            await index.RemoveAsync(articleId, ct);
        }
        catch
        {
        }
    }

    public async Task<ServiceResult<int>> ReindexAsync(CancellationToken ct)
    {
        if (!index.IsAvailable)
            return ServiceResult<int>.Failure("سرویس جستجوی دستیار در دسترس نیست.", ErrorType.BusinessRule);

        var indexed = 0;
        var articles = await articleRepository.ListPublishedAsync(ct);
        foreach (var article in articles)
        {
            var embedding = await TryEmbedAsync($"{article.Title}\n{article.Content}", ct);
            await index.IndexAsync(
                new AssistantIndexDocument
                {
                    Id = $"article:{article.Id.Value}",
                    SourceType = "article",
                    SourceId = article.Id.Value,
                    Title = article.Title,
                    Content = article.Content,
                    Url = null,
                    Embedding = embedding,
                    UpdatedAt = article.UpdatedAt
                },
                ct);
            indexed++;
        }

        var productLimit = _options.ReindexProductLimit <= 0 ? 500 : _options.ReindexProductLimit;
        var products = await productQueryService.ListPublicForIndexAsync(productLimit, ct);
        foreach (var product in products)
        {
            var content = AssistantDataMasker.ToUntrustedContext(product.Description);
            var embedding = await TryEmbedAsync($"{product.Name}\n{content}", ct);
            await index.IndexAsync(
                new AssistantIndexDocument
                {
                    Id = $"product:{product.Id}",
                    SourceType = "product",
                    SourceId = product.Id,
                    Title = product.Name,
                    Content = content,
                    Url = $"/products/{product.Slug}",
                    Embedding = embedding,
                    UpdatedAt = DateTime.UtcNow
                },
                ct);
            indexed++;
        }

        return ServiceResult<int>.Success(indexed);
    }

    private async Task<IReadOnlyList<AssistantSourceDto>> KeywordFallbackAsync(
        string query,
        int limit,
        CancellationToken ct)
    {
        var sources = new List<AssistantSourceDto>();

        var articles = await articleRepository.SearchPublishedAsync(query, limit, ct);
        sources.AddRange(articles.Select(article => new AssistantSourceDto
        {
            Type = "article",
            SourceId = article.Id.Value,
            Title = article.Title,
            Url = null,
            Snippet = Truncate(article.Content)
        }));

        var products = await productQueryService.SearchPublicAsync(query, limit, ct);
        sources.AddRange(products.Select(product => new AssistantSourceDto
        {
            Type = "product",
            SourceId = product.Id,
            Title = product.Name,
            Url = $"/products/{product.Slug}",
            Snippet = Truncate(product.Description)
        }));

        return sources.Take(limit).ToList();
    }

    private async Task<float[]?> TryEmbedAsync(string text, CancellationToken ct)
    {
        try
        {
            var vector = await embeddingService.EmbedAsync(text, ct);
            return vector is { Length: > 0 } ? vector : null;
        }
        catch
        {
            return null;
        }
    }

    private static AssistantSourceDto ToSource(AssistantIndexHit hit) => new()
    {
        Type = hit.SourceType,
        SourceId = hit.SourceId,
        Title = hit.Title,
        Url = hit.Url,
        Snippet = Truncate(AssistantDataMasker.ToUntrustedContext(hit.Content))
    };

    private static string Truncate(string? value)
    {
        var text = AssistantDataMasker.ToUntrustedContext(value);
        return text.Length <= SnippetLength ? text : $"{text[..SnippetLength]}…";
    }
}
