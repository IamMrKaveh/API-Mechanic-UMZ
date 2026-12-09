using Application.Common.Interfaces;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Tests.Infrastructure.Persistence;

public class PostgresDatabaseConstraintClassifierTests
{
    private readonly PostgresDatabaseConstraintClassifier _sut = new();

    [Fact]
    public void Classify_UniqueViolationSqlState_ReturnsUniqueViolation()
    {
        var pgEx = new PostgresException("duplicate key", "ERROR", "ERROR", "23505");
        var exception = new DbUpdateException("save failed", pgEx);

        var violation = _sut.Classify(exception);

        violation.ShouldNotBeNull();
        violation!.Kind.ShouldBe(DatabaseConstraintViolationKind.UniqueViolation);
    }

    [Fact]
    public void Classify_ForeignKeyViolationSqlState_ReturnsForeignKeyViolation()
    {
        var pgEx = new PostgresException("fk violation", "ERROR", "ERROR", "23503");
        var exception = new DbUpdateException("save failed", pgEx);

        var violation = _sut.Classify(exception);

        violation.ShouldNotBeNull();
        violation!.Kind.ShouldBe(DatabaseConstraintViolationKind.ForeignKeyViolation);
    }

    [Fact]
    public void Classify_DirectPostgresException_IsClassified()
    {
        var pgEx = new PostgresException("duplicate key", "ERROR", "ERROR", "23505");

        var violation = _sut.Classify(pgEx);

        violation.ShouldNotBeNull();
        violation!.Kind.ShouldBe(DatabaseConstraintViolationKind.UniqueViolation);
    }

    [Fact]
    public void Classify_OtherSqlState_ReturnsNull()
    {
        var pgEx = new PostgresException("value too long", "ERROR", "ERROR", "22001");
        var exception = new DbUpdateException("save failed", pgEx);

        _sut.Classify(exception).ShouldBeNull();
    }

    [Fact]
    public void Classify_NonDatabaseException_ReturnsNull()
    {
        _sut.Classify(new InvalidOperationException("boom")).ShouldBeNull();
    }

    [Fact]
    public void Classify_NullException_Throws()
    {
        Should.Throw<ArgumentNullException>(() => _sut.Classify(null!));
    }
}
