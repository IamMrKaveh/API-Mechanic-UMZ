using Domain.Assistant.Enums;
using Domain.Assistant.ValueObjects;

namespace Domain.Assistant.Entities;

public sealed class ConversationMessage : Entity<ConversationMessageId>
{
    private ConversationMessage()
    { }

    public ConversationId ConversationId { get; private set; } = default!;
    public ConversationRole Role { get; private set; }
    public string Content { get; private set; } = string.Empty;
    public string? SourcesJson { get; private set; }
    public int TokenCount { get; private set; }
    public bool Degraded { get; private set; }
    public DateTime CreatedAt { get; private set; }

    internal static ConversationMessage Create(
        ConversationMessageId id,
        ConversationId conversationId,
        ConversationRole role,
        string content,
        string? sourcesJson,
        int tokenCount,
        bool degraded,
        DateTime now)
    {
        return new ConversationMessage
        {
            Id = id,
            ConversationId = conversationId,
            Role = role,
            Content = content,
            SourcesJson = sourcesJson,
            TokenCount = tokenCount < 0 ? 0 : tokenCount,
            Degraded = degraded,
            CreatedAt = now
        };
    }
}
