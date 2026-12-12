namespace Tests.TestInfrastructure.Database;

public static class ContainerTestGuard
{
    public const string RequireContainersVariable = "MECHANIC_REQUIRE_CONTAINERS";

    public static bool RequireContainersEnabled(Func<string, string?>? getEnvironmentVariable = null)
    {
        var value = (getEnvironmentVariable ?? Environment.GetEnvironmentVariable)(RequireContainersVariable);
        return string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
    }

    public static void ThrowIfUnavailable(
        bool isAvailable,
        string? reason,
        Func<string, string?>? getEnvironmentVariable = null)
    {
        if (isAvailable)
            return;

        if (RequireContainersEnabled(getEnvironmentVariable))
        {
            throw new InvalidOperationException(
                reason ?? "Container engine is not available and MECHANIC_REQUIRE_CONTAINERS=true.");
        }
    }
}
