using Domain.Assistant.Aggregates;
using Domain.Assistant.Entities;
using Domain.Assistant.Interfaces;
using Domain.Assistant.ValueObjects;
using Infrastructure.Persistence.Repositories;

namespace Infrastructure.Assistant.Repositories;

public sealed class KnowledgeArticleRepository(DBContext context)
    : RepositoryBase<KnowledgeArticle, KnowledgeArticleId>(context), IKnowledgeArticleRepository
{
    public async Task<IReadOnlyList<KnowledgeArticle>> ListAllAsync(CancellationToken ct = default)
        => await Context.KnowledgeArticles
            .AsNoTracking()
            .OrderByDescending(a => a.UpdatedAt)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<KnowledgeArticle>> ListPublishedAsync(CancellationToken ct = default)
        => await Context.KnowledgeArticles
            .AsNoTracking()
            .Where(a => a.IsPublished)
            .OrderByDescending(a => a.UpdatedAt)
            .ToListAsync(ct);

    public async Task<IReadOnlyList<KnowledgeArticle>> SearchPublishedAsync(
        string query,
        int limit,
        CancellationToken ct = default)
    {
        var pattern = query.Trim().ToLowerInvariant();
        var take = limit < 1 ? 5 : Math.Min(limit, 50);

        return await Context.KnowledgeArticles
            .AsNoTracking()
            .Where(a => a.IsPublished
                && (a.Title.ToLower().Contains(pattern) || a.Content.ToLower().Contains(pattern)))
            .OrderByDescending(a => a.UpdatedAt)
            .Take(take)
            .ToListAsync(ct);
    }

    public void Remove(KnowledgeArticle article)
        => Context.KnowledgeArticles.Remove(article);
}

public sealed class ConversationRepository(DBContext context) : IConversationRepository
{
    public async Task<Conversation?> GetByIdWithMessagesAsync(
        ConversationId id,
        CancellationToken ct = default)
        => await context.Conversations
            .Include(c => c.Messages)
            .FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task AddAsync(Conversation conversation, CancellationToken ct = default)
        => await context.Conversations.AddAsync(conversation, ct);

    public void Update(Conversation conversation)
        => context.Conversations.Update(conversation);

    public async Task<IReadOnlyList<Conversation>> ListExpiredAsync(
        DateTime cutoff,
        int limit,
        CancellationToken ct = default)
    {
        var take = limit < 1 ? 200 : limit;

        return await context.Conversations
            .Where(c => c.LastMessageAt < cutoff)
            .OrderBy(c => c.LastMessageAt)
            .Take(take)
            .ToListAsync(ct);
    }

    public void RemoveConversations(IEnumerable<Conversation> conversations)
        => context.Conversations.RemoveRange(conversations);

    public async Task<int> GetTokensUsedSinceAsync(DateTime sinceUtc, CancellationToken ct = default)
        => await context.ConversationMessages
            .AsNoTracking()
            .Where(m => m.CreatedAt >= sinceUtc)
            .SumAsync(m => (int?)m.TokenCount, ct) ?? 0;
}
