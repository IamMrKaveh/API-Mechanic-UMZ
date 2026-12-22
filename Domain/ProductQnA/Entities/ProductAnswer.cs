using Domain.ProductQnA.Enums;
using Domain.ProductQnA.ValueObjects;
using Domain.User.ValueObjects;

namespace Domain.ProductQnA.Entities;

public sealed class ProductAnswer : Entity<AnswerId>
{
    private const int MinBodyLength = 2;
    private const int MaxBodyLength = 1000;

    public QuestionId QuestionId { get; private set; } = default!;
    public UserId AuthorUserId { get; private set; } = default!;
    public AnswerAuthorKind AuthorKind { get; private set; }
    public string Body { get; private set; } = string.Empty;
    public QuestionStatus Status { get; private set; } = QuestionStatus.Pending;
    public DateTime CreatedAt { get; private set; }
    public DateTime? ApprovedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    private ProductAnswer()
    { }

    private ProductAnswer(
        AnswerId id,
        QuestionId questionId,
        UserId authorUserId,
        AnswerAuthorKind authorKind,
        string body) : base(id)
    {
        QuestionId = questionId;
        AuthorUserId = authorUserId;
        AuthorKind = authorKind;
        Body = body;
        Status = QuestionStatus.Pending;
        CreatedAt = DateTime.UtcNow;
    }

    internal static ProductAnswer Create(
        QuestionId questionId,
        UserId authorUserId,
        AnswerAuthorKind authorKind,
        string body)
    {
        Guard.Against.Null(questionId, nameof(questionId));
        Guard.Against.Null(authorUserId, nameof(authorUserId));

        var trimmed = (body ?? string.Empty).Trim();
        if (trimmed.Length < MinBodyLength)
            throw new DomainException($"متن پاسخ باید حداقل {MinBodyLength} کاراکتر باشد.");

        if (trimmed.Length > MaxBodyLength)
            throw new DomainException($"متن پاسخ نمی‌تواند بیش از {MaxBodyLength} کاراکتر باشد.");

        return new ProductAnswer(AnswerId.NewId(), questionId, authorUserId, authorKind, trimmed);
    }

    internal void Approve(DateTime now)
    {
        if (Status == QuestionStatus.Approved) return;

        Status = QuestionStatus.Approved;
        ApprovedAt = now;
        UpdatedAt = now;
    }

    internal void Reject(DateTime now)
    {
        if (Status == QuestionStatus.Rejected) return;

        Status = QuestionStatus.Rejected;
        UpdatedAt = now;
    }
}
