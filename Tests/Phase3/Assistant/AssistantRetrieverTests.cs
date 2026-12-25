using Application.Assistant.Contracts;
using Application.Assistant.Features.Shared;
using Application.Assistant.Options;
using Application.Assistant.Services;
using Domain.Assistant.Aggregates;
using Domain.Assistant.Interfaces;
using Microsoft.Extensions.Options;

namespace Tests.Phase3.Assistant;

public class AssistantRetrieverTests
{
    private static readonly DateTime Now = new(2026, 12, 25, 9, 0, 0, DateTimeKind.Utc);

    private readonly IAssistantIndex _index = Substitute.For<IAssistantIndex>();
    private readonly IEmbeddingService _embeddings = Substitute.For<IEmbeddingService>();
    private readonly IKnowledgeArticleRepository _articles = Substitute.For<IKnowledgeArticleRepository>();
    private readonly IAssistantProductQueryService _products = Substitute.For<IAssistantProductQueryService>();
    private readonly AssistantOptions _options = new();

    public AssistantRetrieverTests()
    {
        _index.IsAvailable.Returns(true);
    }

    private AssistantRetriever Create() => new(
        _index,
        _embeddings,
        _articles,
        _products,
        Options.Create(_options));

    private static KnowledgeArticle Article(bool published = true)
        => KnowledgeArticle.Create("سیاست ارسال", "Policy", "ارسال سریع", published, Now);

    [Fact]
    public async Task Retrieve_UsesTheIndexWhenAvailableAndMasksSnippets()
    {
        _embeddings.EmbedAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new[] { 0.1f, 0.2f });
        _index.SearchAsync("ارسال", Arg.Any<float[]?>(), 5, Arg.Any<CancellationToken>())
            .Returns(new List<AssistantIndexHit>
            {
                new("article", Guid.NewGuid(), "سیاست ارسال", "تماس 09123456789", null)
            });

        var sources = await Create().RetrieveAsync("ارسال", CancellationToken.None);

        sources.Count.ShouldBe(1);
        sources[0].Type.ShouldBe("article");
        sources[0].Title.ShouldBe("سیاست ارسال");
        sources[0].Snippet.ShouldNotContain("09123456789");
        sources[0].Snippet.ShouldContain(AssistantDataMasker.PhonePlaceholder);
        await _articles.DidNotReceive().SearchPublishedAsync(
            Arg.Any<string>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Retrieve_WhenEmbeddingIsUnavailable_SearchesTheIndexWithoutAVector()
    {
        _embeddings.EmbedAsync(Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns((float[]?)null);
        _index.SearchAsync("ارسال", null, 5, Arg.Any<CancellationToken>())
            .Returns(new List<AssistantIndexHit>
            {
                new("product", Guid.NewGuid(), "کالا", "توضیح", "/products/kala")
            });

        var sources = await Create().RetrieveAsync("ارسال", CancellationToken.None);

        sources.Count.ShouldBe(1);
        sources[0].Url.ShouldBe("/products/kala");
        await _index.Received(1).SearchAsync("ارسال", null, 5, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Retrieve_WhenIndexFails_FallsBackToKeywordSearch()
    {
        _index.SearchAsync(Arg.Any<string>(), Arg.Any<float[]?>(), Arg.Any<int>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromException<IReadOnlyList<AssistantIndexHit>>(new InvalidOperationException("down")));
        _articles.SearchPublishedAsync("ارسال", 5, Arg.Any<CancellationToken>())
            .Returns(new List<KnowledgeArticle> { Article() });
        _products.SearchPublicAsync("ارسال", 5, Arg.Any<CancellationToken>())
            .Returns(new List<AssistantProductInfo>
            {
                new(Guid.NewGuid(), "کالای ارسالی", "kala", "توضیح", 100_000m)
            });

        var sources = await Create().RetrieveAsync("ارسال", CancellationToken.None);

        sources.Count.ShouldBe(2);
        sources[0].Type.ShouldBe("article");
        sources[1].Type.ShouldBe("product");
        sources[1].Url.ShouldBe("/products/kala");
    }

    [Fact]
    public async Task Retrieve_WhenIndexIsUnavailable_UsesKeywordSearchDirectly()
    {
        _index.IsAvailable.Returns(false);
        _articles.SearchPublishedAsync("ارسال", 5, Arg.Any<CancellationToken>())
            .Returns(new List<KnowledgeArticle> { Article() });
        _products.SearchPublicAsync("ارسال", 5, Arg.Any<CancellationToken>())
            .Returns(new List<AssistantProductInfo>());

        var sources = await Create().RetrieveAsync("ارسال", CancellationToken.None);

        sources.Count.ShouldBe(1);
        await _index.DidNotReceive().SearchAsync(
            Arg.Any<string>(), Arg.Any<float[]?>(), Arg.Any<int>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Retrieve_WithEmptyQueryReturnsNothing()
    {
        (await Create().RetrieveAsync("   ", CancellationToken.None)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Reindex_IndexesPublishedArticlesAndPublicProducts()
    {
        _articles.ListPublishedAsync(Arg.Any<CancellationToken>())
            .Returns(new List<KnowledgeArticle> { Article() });
        _products.ListPublicForIndexAsync(500, Arg.Any<CancellationToken>())
            .Returns(new List<AssistantProductInfo>
            {
                new(Guid.NewGuid(), "کالا", "kala", "توضیح", 50_000m)
            });
        _embeddings.EmbedAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(new[] { 1f, 0f });

        var result = await Create().ReindexAsync(CancellationToken.None);

        result.ShouldBeSuccess();
        result.Value.ShouldBe(2);
        await _index.Received(2).IndexAsync(Arg.Any<AssistantIndexDocument>(), Arg.Any<CancellationToken>());
        await _index.Received(1).IndexAsync(
            Arg.Is<AssistantIndexDocument>(d => d != null && d.Id.StartsWith("article:") && d.Embedding != null),
            Arg.Any<CancellationToken>());
        await _index.Received(1).IndexAsync(
            Arg.Is<AssistantIndexDocument>(d => d != null && d.Id.StartsWith("product:") && d.Url == "/products/kala"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Reindex_WhenIndexUnavailable_ReturnsBusinessRuleFailure()
    {
        _index.IsAvailable.Returns(false);

        var result = await Create().ReindexAsync(CancellationToken.None);

        result.ShouldFailWithType(ErrorType.BusinessRule);
    }

    [Fact]
    public async Task IndexArticle_WhenUnpublished_RemovesItAndSwallowsIndexErrors()
    {
        var article = Article(published: false);
        _index.RemoveAsync(article.Id.Value, Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new InvalidOperationException("down")));

        await Should.NotThrowAsync(() => Create().IndexArticleAsync(article, CancellationToken.None));

        await _index.Received(1).RemoveAsync(article.Id.Value, Arg.Any<CancellationToken>());
        await _index.DidNotReceive().IndexAsync(Arg.Any<AssistantIndexDocument>(), Arg.Any<CancellationToken>());
    }
}
