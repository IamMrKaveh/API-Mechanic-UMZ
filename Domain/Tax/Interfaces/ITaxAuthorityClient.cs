using Domain.Tax.Aggregates;

namespace Domain.Tax.Interfaces;

public sealed record TaxAuthoritySubmissionResult(
    bool IsAccepted,
    bool IsRetryable,
    string? Reference,
    string? Error);

public interface ITaxAuthorityClient
{
    Task<TaxAuthoritySubmissionResult> SubmitAsync(Invoice invoice, CancellationToken ct = default);
}
