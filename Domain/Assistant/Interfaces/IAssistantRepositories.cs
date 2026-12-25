using Domain.Assistant.Aggregates;
using Domain.Assistant.ValueObjects;
using Domain.Common.Interfaces;

namespace Domain.Assistant.Interfaces;

public interface IKnowledgeArticleRepository : IRepository<KnowledgeArticle, KnowledgeArticleId>
{
    Task<IReadOnlyList<KnowledgeArticle>> ListAllAsync(CancellationToken ct = default);

    Task<IReadOnlyList<KnowledgeArticle>> ListPublishedAsync(CancellationToken ct = default);

    Task<IReadOnlyList<KnowledgeArticle>> SearchPublishedAsync(
        string query,
        int limit,
        CancellationToken ct = default);

    void Remove(KnowledgeArticle article);
}

public interface IConversationRepository
{
    Task<Conversation?> GetByIdWithMessagesAsync(ConversationId id, CancellationToken ct = default);

    Task AddAsync(Conversation conversation, CancellationToken ct = default);

    void Update(Conversation conversation);

    Task<IReadOnlyList<Conversation>> ListExpiredAsync(
        DateTime cutoff,
        int limit,
        CancellationToken ct = default);

    void RemoveConversations(IEnumerable<Conversation> conversations);

    Task<int> GetTokensUsedSinceAsync(DateTime sinceUtc, CancellationToken ct = default);
}
