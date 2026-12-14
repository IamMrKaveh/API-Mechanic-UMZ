namespace Tests.TestInfrastructure.Database;

public class LocalPostgresConnectionGuardTests
{
    [Theory]
    [InlineData("localhost")]
    [InlineData("127.0.0.1")]
    [InlineData("::1")]
    public void ThrowIfNotLocal_WithLoopbackHost_DoesNotThrow(string host)
    {
        var connectionString = new NpgsqlConnectionStringBuilder
        {
            Host = host,
            Database = "ledka_tests",
            Username = "postgres"
        }.ConnectionString;

        Should.NotThrow(() => LocalPostgresConnectionGuard.ThrowIfNotLocal(connectionString));
    }

    [Fact]
    public void ThrowIfNotLocal_WithRemoteHost_ThrowsWithoutEchoingHost()
    {
        var connectionString = new NpgsqlConnectionStringBuilder
        {
            Host = "cloud.invalid",
            Database = "ledka",
            Username = "postgres"
        }.ConnectionString;

        var exception = Should.Throw<InvalidOperationException>(
            () => LocalPostgresConnectionGuard.ThrowIfNotLocal(connectionString));

        exception.Message.ShouldContain("local Postgres container");
        exception.Message.ShouldNotContain("cloud.invalid");
    }
}
