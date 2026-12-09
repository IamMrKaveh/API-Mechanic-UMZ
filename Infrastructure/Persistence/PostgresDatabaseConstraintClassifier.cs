using Application.Common.Interfaces;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Infrastructure.Persistence;

/// <summary>
/// Maps provider persistence exceptions to the provider-agnostic
/// <see cref="IDatabaseConstraintClassifier"/> contract so Application code
/// does not reference Npgsql or EF Core exception types.
/// </summary>
public sealed class PostgresDatabaseConstraintClassifier : IDatabaseConstraintClassifier
{
    public DatabaseConstraintViolation? Classify(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);

        var postgresException = exception switch
        {
            DbUpdateException dbUpdate when dbUpdate.InnerException is PostgresException pg => pg,
            PostgresException pg => pg,
            _ => null
        };

        return postgresException?.SqlState switch
        {
            // unique_violation
            "23505" => new DatabaseConstraintViolation(
                DatabaseConstraintViolationKind.UniqueViolation,
                postgresException.ConstraintName),
            // foreign_key_violation
            "23503" => new DatabaseConstraintViolation(
                DatabaseConstraintViolationKind.ForeignKeyViolation,
                postgresException.ConstraintName),
            _ => null
        };
    }
}
