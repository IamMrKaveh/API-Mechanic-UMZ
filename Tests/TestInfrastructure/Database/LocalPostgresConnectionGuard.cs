namespace Tests.TestInfrastructure.Database;

public static class LocalPostgresConnectionGuard
{
    public static void ThrowIfNotLocal(string connectionString)
    {
        var host = new NpgsqlConnectionStringBuilder(connectionString).Host?.Trim();
        if (host is "localhost" or "127.0.0.1" or "::1" or "[::1]")
            return;

        throw new InvalidOperationException(
            "Test database connections must target the local Postgres container; remote hosts are forbidden.");
    }
}
