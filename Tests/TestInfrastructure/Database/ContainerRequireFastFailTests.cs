namespace Tests.TestInfrastructure.Database;

[CollectionDefinition("ContainerEnvSerial", DisableParallelization = true)]
public sealed class ContainerEnvSerialCollection : ICollectionFixture<PostgresContainerFixture>
{
}

[Collection("ContainerEnvSerial")]
public sealed class ContainerRequireFastFailTests
{
    private sealed class ProbeBase(PostgresContainerFixture fixture) : IntegrationTestBase(fixture)
    {
    }

    [Fact]
    public async Task InitializeAsync_WhenContainersRequiredAndEngineUnavailable_ThrowsInsteadOfSkipping()
    {
        var originalRequire = Environment.GetEnvironmentVariable("MECHANIC_REQUIRE_CONTAINERS");
        try
        {
            Environment.SetEnvironmentVariable("MECHANIC_REQUIRE_CONTAINERS", "true");

            var sut = new ProbeBase(new PostgresContainerFixture());

            await Should.ThrowAsync<InvalidOperationException>(() => sut.InitializeAsync());
        }
        finally
        {
            Environment.SetEnvironmentVariable("MECHANIC_REQUIRE_CONTAINERS", originalRequire);
        }
    }

    [Fact]
    public async Task InitializeAsync_WhenContainersNotRequiredAndEngineUnavailable_Skips()
    {
        var originalRequire = Environment.GetEnvironmentVariable("MECHANIC_REQUIRE_CONTAINERS");
        try
        {
            Environment.SetEnvironmentVariable("MECHANIC_REQUIRE_CONTAINERS", null);

            var sut = new ProbeBase(new PostgresContainerFixture());

            await Should.ThrowAsync<Xunit.SkipException>(() => sut.InitializeAsync());
        }
        finally
        {
            Environment.SetEnvironmentVariable("MECHANIC_REQUIRE_CONTAINERS", originalRequire);
        }
    }
}
