using Domain.Assistant.Entities;
using Domain.Assistant.Enums;
using Domain.Assistant.ValueObjects;
using Domain.Support.ValueObjects;
using Domain.User.ValueObjects;

namespace Domain.Assistant.Aggregates;

public sealed class Conversation : AggregateRoot<ConversationId>
{
    public const int MaxMessageLength = 8_000;
    public const int MaxSourcesLength = 4_000;

    private readonly List<ConversationMessage> _messages = [];

    private Conversation()
    { }

    public UserId UserId { get; private set; } = default!;
    public TicketId? TicketId { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }
    public DateTime LastMessageAt { get; private set; }

    public IReadOnlyList<ConversationMessage> Messages => _messages.AsReadOnly();

    public bool IsHandedOff => TicketId is not null;

    public static Conversation Start(UserId userId, DateTime now)
    {
        if (userId is null)
            throw new DomainException("شناسه کاربر برای گفتگو الزامی است.");

        return new Conversation
        {
            Id = ConversationId.NewId(),
            UserId = userId,
            CreatedAt = now,
            UpdatedAt = now,
            LastMessageAt = now
        };
    }

    public ConversationMessage AddMessage(
        ConversationRole role,
        string content,
        string? sourcesJson,
        int tokenCount,
        bool degraded,
        DateTime now,
        ConversationMessageId? messageId = null)
    {
        if (string.IsNullOrWhiteSpace(content))
            throw new DomainException("متن پیام گفتگو الزامی است.");

        var trimmed = content.Trim();
        if (trimmed.Length > MaxMessageLength)
            throw new DomainException($"متن پیام گفتگو حداکثر {MaxMessageLength} نویسه است.");

        if (sourcesJson is not null && sourcesJson.Length > MaxSourcesLength)
            sourcesJson = sourcesJson[..MaxSourcesLength];

        var message = ConversationMessage.Create(
            messageId ?? ConversationMessageId.NewId(),
            Id,
            role,
            trimmed,
            sourcesJson,
            tokenCount,
            degraded,
            now);
        _messages.Add(message);
        UpdatedAt = now;
        LastMessageAt = now;
        IncrementVersion();

        return message;
    }

    public void MarkHandedOff(TicketId ticketId, DateTime now)
    {
        if (ticketId is null)
            throw new DomainException("شناسه تیکت برای واگذاری گفتگو الزامی است.");

        if (TicketId is not null)
            return;

        TicketId = ticketId;
        UpdatedAt = now;
        IncrementVersion();
    }
}
