namespace Domain.Assistant.ValueObjects;

public sealed record KnowledgeArticleId : StronglyTypedId<KnowledgeArticleId>
{
    private KnowledgeArticleId(Guid value) : base(value) { }

    public static implicit operator Guid(KnowledgeArticleId id) => id.Value;
}

public sealed record ConversationId : StronglyTypedId<ConversationId>
{
    private ConversationId(Guid value) : base(value) { }

    public static implicit operator Guid(ConversationId id) => id.Value;
}

public sealed record ConversationMessageId : StronglyTypedId<ConversationMessageId>
{
    private ConversationMessageId(Guid value) : base(value) { }

    public static implicit operator Guid(ConversationMessageId id) => id.Value;
}
