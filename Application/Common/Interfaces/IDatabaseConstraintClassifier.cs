namespace Application.Common.Interfaces;

/// <summary>
/// Provider-agnostic classification of database constraint violations.
/// Implemented in Infrastructure so Application code never depends on a
/// specific provider's exception types (e.g. Npgsql's PostgresException).
/// </summary>
public interface IDatabaseConstraintClassifier
{
    /// <summary>
    /// Returns the classified violation for <paramref name="exception"/>, or
    /// <see langword="null"/> when the exception is not a recognized
    /// constraint violation.
    /// </summary>
    DatabaseConstraintViolation? Classify(Exception exception);
}

public enum DatabaseConstraintViolationKind
{
    UniqueViolation,
    ForeignKeyViolation
}

public sealed record DatabaseConstraintViolation(
    DatabaseConstraintViolationKind Kind,
    string? ConstraintName);
