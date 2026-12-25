namespace Application.Assistant.Features.Shared;

public sealed record KnowledgeArticleDto
{
    public Guid Id { get; init; }
    public string Title { get; init; } = string.Empty;
    public string Category { get; init; } = string.Empty;
    public string Content { get; init; } = string.Empty;
    public bool IsPublished { get; init; }
    public DateTime CreatedAt { get; init; }
    public DateTime UpdatedAt { get; init; }
}

public sealed record AssistantSourceDto
{
    public string Type { get; init; } = string.Empty;
    public Guid SourceId { get; init; }
    public string Title { get; init; } = string.Empty;
    public string? Url { get; init; }
    public string Snippet { get; init; } = string.Empty;
}

public sealed record AssistantHandoffDto
{
    public Guid TicketId { get; init; }
    public string TicketSubject { get; init; } = string.Empty;
}

public sealed record TicketSuggestionDto
{
    public string SuggestedCategory { get; init; } = string.Empty;
    public string SuggestedPriority { get; init; } = string.Empty;
    public string DraftReply { get; init; } = string.Empty;
    public bool Degraded { get; init; }
}

public sealed record AssistantReindexDto
{
    public int IndexedCount { get; init; }
}
