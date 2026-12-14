using SharedKernel.Abstractions.Interfaces;

namespace Tests.TestInfrastructure.Stubs;

public sealed class TestClockDateTimeProvider : IDateTimeProvider
{
    public DateTime UtcNow => TestClock.UtcNow;

    public DateOnly Today => DateOnly.FromDateTime(TestClock.UtcNow);
}
