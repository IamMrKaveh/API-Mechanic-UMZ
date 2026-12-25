using Application.Assistant.Features.Shared;
using Domain.Assistant.Aggregates;

namespace Application.Assistant.Features.Commands;

public static class AssistantMapper
{
    public static KnowledgeArticleDto ToDto(KnowledgeArticle article) => new()
    {
        Id = article.Id.Value,
        Title = article.Title,
        Category = article.Category,
        Content = article.Content,
        IsPublished = article.IsPublished,
        CreatedAt = article.CreatedAt,
        UpdatedAt = article.UpdatedAt
    };
}
