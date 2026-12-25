using Application.Assistant.Features.Shared;
using Domain.Assistant.Aggregates;

namespace Application.Assistant.Contracts;

public sealed record ChatMessage(string Role, string Content);

public sealed record ChatCompletionRequest(
    IReadOnlyList<ChatMessage> Messages,
    int MaxTokens,
    double Temperature = 0.2);

public interface IChatModelClient
{
    IAsyncEnumerable<string> StreamAsync(ChatCompletionRequest request, CancellationToken ct);

    Task<string> CompleteAsync(ChatCompletionRequest request, CancellationToken ct);
}

public interface IEmbeddingService
{
    Task<float[]?> EmbedAsync(string text, CancellationToken ct = default);
}

public sealed class AssistantIndexDocument
{
    public string Id { get; set; } = string.Empty;
    public string SourceType { get; set; } = string.Empty;
    public Guid SourceId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public string? Url { get; set; }
    public float[]? Embedding { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public sealed record AssistantIndexHit(
    string SourceType,
    Guid SourceId,
    string Title,
    string Content,
    string? Url);

public interface IAssistantIndex
{
    bool IsAvailable { get; }

    Task IndexAsync(AssistantIndexDocument document, CancellationToken ct = default);

    Task RemoveAsync(Guid sourceId, CancellationToken ct = default);

    Task<IReadOnlyList<AssistantIndexHit>> SearchAsync(
        string query,
        float[]? embedding,
        int limit,
        CancellationToken ct = default);
}

public sealed record AssistantProductInfo(
    Guid Id,
    string Name,
    string Slug,
    string Description,
    decimal Price);

public interface IAssistantProductQueryService
{
    Task<IReadOnlyList<AssistantProductInfo>> SearchPublicAsync(
        string query,
        int limit,
        CancellationToken ct = default);

    Task<IReadOnlyList<AssistantProductInfo>> ListPublicForIndexAsync(
        int limit,
        CancellationToken ct = default);
}

public sealed record AssistantOrderInfo(
    Guid Id,
    string OrderNumber,
    string Status,
    string StatusDisplayName,
    decimal FinalAmount,
    int ItemCount,
    DateTime CreatedAt);

public interface IAssistantOrderQueryService
{
    Task<IReadOnlyList<AssistantOrderInfo>> GetRecentOrdersAsync(
        Guid userId,
        int limit,
        CancellationToken ct = default);

    Task<AssistantOrderInfo?> FindOrderAsync(
        Guid userId,
        string identifier,
        CancellationToken ct = default);
}

public sealed record AssistantChatSession(
    Guid ConversationId,
    Guid UserMessageId,
    Guid AssistantMessageId,
    IReadOnlyList<AssistantSourceDto> Sources,
    bool Grounded,
    bool CanHandoff,
    string? ImmediateAnswer,
    IReadOnlyList<ChatMessage> PromptMessages,
    string MaskedUserMessage,
    int PromptTokenEstimate);

public sealed record AssistantStreamEvent(string Type, object Data);

public sealed record AssistantStreamMeta(Guid ConversationId, Guid MessageId);

public sealed record AssistantStreamSources(IReadOnlyList<AssistantSourceDto> Sources);

public sealed record AssistantStreamDelta(string Text);

public sealed record AssistantStreamDone(
    Guid ConversationId,
    Guid MessageId,
    bool Grounded,
    bool CanHandoff,
    bool Degraded);

public interface IAssistantChatService
{
    Task<ServiceResult<AssistantChatSession>> PrepareAsync(
        Guid? conversationId,
        string message,
        CancellationToken ct);

    IAsyncEnumerable<AssistantStreamEvent> StreamAsync(
        AssistantChatSession session,
        CancellationToken ct);

    Task<ServiceResult<int>> PurgeExpiredAsync(CancellationToken ct = default);
}

public interface IAssistantRetriever
{
    Task<IReadOnlyList<AssistantSourceDto>> RetrieveAsync(string query, CancellationToken ct);

    Task IndexArticleAsync(KnowledgeArticle article, CancellationToken ct);

    Task RemoveArticleAsync(Guid articleId, CancellationToken ct);

    Task<ServiceResult<int>> ReindexAsync(CancellationToken ct);
}
