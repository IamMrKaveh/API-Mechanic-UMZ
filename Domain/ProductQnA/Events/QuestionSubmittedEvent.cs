using Domain.Product.ValueObjects;
using Domain.ProductQnA.ValueObjects;
using Domain.User.ValueObjects;

namespace Domain.ProductQnA.Events;

public sealed record QuestionSubmittedEvent(
    QuestionId QuestionId,
    ProductId ProductId,
    UserId UserId,
    string Body) : DomainEvent;
