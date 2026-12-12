using SharedKernel.Abstractions.Interfaces;

namespace Tests.TestInfrastructure.Stubs;

public sealed class SettableDateTimeProvider(DateTime utcNow) : IDateTimeProvider
{
    private DateTime _utcNow = Normalize(utcNow);

    public DateTime UtcNow => _utcNow;

    public DateOnly Today => DateOnly.FromDateTime(_utcNow);

    public void Set(DateTime value) => _utcNow = Normalize(value);

    public void Advance(TimeSpan delta) => _utcNow += delta;

    private static DateTime Normalize(DateTime value) =>
        value.Kind == DateTimeKind.Utc ? value : DateTime.SpecifyKind(value, DateTimeKind.Utc);
}
