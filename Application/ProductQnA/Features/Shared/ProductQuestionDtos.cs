using Domain.ProductQnA.Aggregates;
using Domain.ProductQnA.Entities;
using Domain.ProductQnA.ValueObjects;

namespace Application.ProductQnA.Features.Shared;

public sealed record ProductAnswerDto
{
    public Guid Id { get; init; }
    public Guid AuthorUserId { get; init; }
    public string AuthorKind { get; init; } = string.Empty;
    public string Body { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public DateTime CreatedAt { get; init; }
    public DateTime? ApprovedAt { get; init; }
}

public sealed record ProductQuestionDto
{
    public Guid Id { get; init; }
    public Guid ProductId { get; init; }
    public Guid UserId { get; init; }
    public string UserFullName { get; init; } = string.Empty;
    public string Body { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public DateTime CreatedAt { get; init; }
    public DateTime? ApprovedAt { get; init; }
    public List<ProductAnswerDto> Answers { get; init; } = [];
}

public static class ProductQuestionMapper
{
    public static ProductAnswerDto ToDto(ProductAnswer answer)
        => new()
        {
            Id = answer.Id.Value,
            AuthorUserId = answer.AuthorUserId.Value,
            AuthorKind = answer.AuthorKind.ToString(),
            Body = answer.Body,
            Status = answer.Status.Value,
            CreatedAt = answer.CreatedAt,
            ApprovedAt = answer.ApprovedAt
        };

    public static ProductQuestionDto ToDto(
        ProductQuestion question,
        string? userFullName = null,
        bool approvedAnswersOnly = false)
        => new()
        {
            Id = question.Id.Value,
            ProductId = question.ProductId.Value,
            UserId = question.UserId.Value,
            UserFullName = userFullName ?? string.Empty,
            Body = question.Body,
            Status = question.Status.Value,
            CreatedAt = question.CreatedAt,
            ApprovedAt = question.ApprovedAt,
            Answers = question.Answers
                .Where(a => !approvedAnswersOnly || a.Status == QuestionStatus.Approved)
                .OrderBy(a => a.CreatedAt)
                .Select(ToDto)
                .ToList()
        };
}
