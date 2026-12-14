namespace Tests;

public static class TestClock
{
    private static long _lastTicks;

    public static DateTime UtcNow
    {
        get
        {
            while (true)
            {
                var nowTicks = DateTime.UtcNow.Ticks;
                var previous = Volatile.Read(ref _lastTicks);
                var next = Math.Max(nowTicks, previous + TimeSpan.TicksPerMillisecond);
                if (Interlocked.CompareExchange(ref _lastTicks, next, previous) == previous)
                {
                    return new DateTime(next, DateTimeKind.Utc);
                }
            }
        }
    }
}
