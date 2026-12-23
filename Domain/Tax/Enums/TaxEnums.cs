namespace Domain.Tax.Enums;

public enum InvoiceType
{
    Invoice = 0,
    CreditNote = 1
}

public enum InvoiceStatus
{
    Issued = 0,
    Submitted = 1,
    Accepted = 2,
    Rejected = 3,
    SubmissionFailed = 4
}

public enum TaxAuthoritySubmissionStatus
{
    NotSubmitted = 0,
    Pending = 1,
    Accepted = 2,
    Rejected = 3,
    Failed = 4
}
