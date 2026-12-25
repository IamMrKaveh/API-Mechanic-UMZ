namespace Presentation.Assistant.Requests;

public sealed record StartAssistantChatRequest(Guid? ConversationId, string Message);

public sealed record HandoffConversationRequest(bool Consent, string? Subject);

public sealed record CreateKnowledgeArticleRequest(
    string Title,
    string Category,
    string Content,
    bool IsPublished);

public sealed record UpdateKnowledgeArticleRequest(
    string Title,
    string Category,
    string Content,
    bool IsPublished);
