using Domain.Assistant.ValueObjects;

namespace Domain.Assistant.Aggregates;

public sealed class KnowledgeArticle : AggregateRoot<KnowledgeArticleId>
{
    public const int MaxTitleLength = 200;
    public const int MaxCategoryLength = 100;
    public const int MaxContentLength = 20_000;

    private KnowledgeArticle()
    { }

    public string Title { get; private set; } = string.Empty;
    public string Category { get; private set; } = string.Empty;
    public string Content { get; private set; } = string.Empty;
    public bool IsPublished { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public static KnowledgeArticle Create(
        string title,
        string category,
        string content,
        bool isPublished,
        DateTime now)
    {
        Validate(title, category, content);

        return new KnowledgeArticle
        {
            Id = KnowledgeArticleId.NewId(),
            Title = title.Trim(),
            Category = category.Trim(),
            Content = content.Trim(),
            IsPublished = isPublished,
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    public void Update(string title, string category, string content, bool isPublished, DateTime now)
    {
        Validate(title, category, content);

        Title = title.Trim();
        Category = category.Trim();
        Content = content.Trim();
        IsPublished = isPublished;
        UpdatedAt = now;
        IncrementVersion();
    }

    public void SetPublished(bool isPublished, DateTime now)
    {
        if (IsPublished == isPublished)
            return;

        IsPublished = isPublished;
        UpdatedAt = now;
        IncrementVersion();
    }

    private static void Validate(string title, string category, string content)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new DomainException("عنوان مقاله دانشنامه الزامی است.");

        if (title.Trim().Length > MaxTitleLength)
            throw new DomainException($"عنوان مقاله حداکثر {MaxTitleLength} نویسه است.");

        if (string.IsNullOrWhiteSpace(category))
            throw new DomainException("دسته‌بندی مقاله دانشنامه الزامی است.");

        if (category.Trim().Length > MaxCategoryLength)
            throw new DomainException($"دسته‌بندی مقاله حداکثر {MaxCategoryLength} نویسه است.");

        if (string.IsNullOrWhiteSpace(content))
            throw new DomainException("متن مقاله دانشنامه الزامی است.");

        if (content.Trim().Length > MaxContentLength)
            throw new DomainException($"متن مقاله حداکثر {MaxContentLength} نویسه است.");
    }
}
