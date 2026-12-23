using Domain.Tax.ValueObjects;

namespace Domain.Tax.Events;

public sealed record InvoiceIssuedEvent(
    InvoiceId InvoiceId,
    Guid OrderId,
    string InvoiceNumber,
    decimal TotalAmount,
    decimal TaxAmount,
    DateTime IssuedAt) : DomainEvent;

public sealed record CreditNoteIssuedEvent(
    InvoiceId CreditNoteId,
    InvoiceId OriginalInvoiceId,
    Guid OrderId,
    string CreditNoteNumber,
    decimal TotalAmount,
    DateTime IssuedAt) : DomainEvent;
