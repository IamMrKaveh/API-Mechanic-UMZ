using Domain.Order.ValueObjects;
using Domain.Payment.ValueObjects;

namespace Domain.Payment.Events;

/// <summary>
/// Raised when a gateway outcome is potentially paid but cannot be completed
/// safely without an operator reviewing the gateway evidence.
/// </summary>
public sealed record PaymentManualReviewRequiredEvent(
    PaymentTransactionId PaymentTransactionId,
    OrderId OrderId,
    string Reason) : DomainEvent;
