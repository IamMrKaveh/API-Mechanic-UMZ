using Domain.Product.ValueObjects;
using Domain.ProductQnA.Entities;
using Domain.ProductQnA.Enums;
using Domain.ProductQnA.Events;
using Domain.ProductQnA.ValueObjects;
using Domain.User.ValueObjects;

namespace Domain.ProductQnA.Aggregates;

public sealed class ProductQuestion : AggregateRoot<QuestionId>
{
    private const int MinBodyLength = 5;
    private const int MaxBodyLength = 500;

    public ProductId ProductId { get; private set; } = default!;
    public UserId UserId { get; private set; } = default!;
    public string Body { get; private set; } = string.Empty;
    public QuestionStatus Status { get; private set; } = QuestionStatus.Pending;
    public DateTime CreatedAt { get; private set; }
    public DateTime? ApprovedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    private readonly List<ProductAnswer> _answers = new();
    public IReadOnlyCollection<ProductAnswer> Answers => _answers.AsReadOnly();

    private ProductQuestion()
    { }

    public static ProductQuestion Create(ProductId productId, UserId userId, string body)
    {
        Guard.Against.Null(productId, nameof(productId));
        Guard.Against.Null(userId, nameof(userId));

        var trimmed = (body ?? string.Empty).Trim();
        if (trimmed.Length < MinBodyLength)
            throw new DomainException($"متن سوال باید حداقل {MinBodyLength} کاراکتر باشد.");

        if (trimmed.Length > MaxBodyLength)
            throw new DomainException($"متن سوال نمی‌تواند بیش از {MaxBodyLength} کاراکتر باشد.");

        var question = new ProductQuestion
        {
            Id = QuestionId.NewId(),
            ProductId = productId,
            UserId = userId,
            Body = trimmed,
            Status = QuestionStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };

        question.RaiseDomainEvent(new QuestionSubmittedEvent(question.Id, productId, userId, trimmed));
        return question;
    }

    public void Approve(DateTime now)
    {
        if (Status == QuestionStatus.Approved) return;

        Status = QuestionStatus.Approved;
        ApprovedAt = now;
        UpdatedAt = now;
    }

    public void Reject(DateTime now)
    {
        if (Status == QuestionStatus.Rejected) return;

        Status = QuestionStatus.Rejected;
        UpdatedAt = now;
    }

    public ProductAnswer Answer(UserId authorUserId, AnswerAuthorKind authorKind, string body)
    {
        if (Status != QuestionStatus.Approved)
            throw new DomainException("پاسخ فقط برای سوال تأییدشده مجاز است.");

        var answer = ProductAnswer.Create(Id, authorUserId, authorKind, body);
        _answers.Add(answer);
        UpdatedAt = DateTime.UtcNow;

        return answer;
    }

    public void ApproveAnswer(AnswerId answerId, DateTime now)
    {
        var answer = FindAnswer(answerId);
        answer.Approve(now);
        UpdatedAt = now;
    }

    public void RejectAnswer(AnswerId answerId, DateTime now)
    {
        var answer = FindAnswer(answerId);
        answer.Reject(now);
        UpdatedAt = now;
    }

    private ProductAnswer FindAnswer(AnswerId answerId)
    {
        var answer = _answers.FirstOrDefault(a => a.Id == answerId);
        if (answer is null)
            throw new DomainException("پاسخ یافت نشد.");

        return answer;
    }
}
