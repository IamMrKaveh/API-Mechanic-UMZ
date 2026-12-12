namespace Tests.TestInfrastructure.Database;

public class ContainerTestGuardTests
{
    [Fact]
    public void ThrowIfUnavailable_WhenAvailableAndRequired_DoesNotThrow()
    {
        Should.NotThrow(() =>
            ContainerTestGuard.ThrowIfUnavailable(true, "engine down", _ => "true"));
    }

    [Fact]
    public void ThrowIfUnavailable_WhenUnavailableAndNotRequired_DoesNotThrow()
    {
        Should.NotThrow(() =>
            ContainerTestGuard.ThrowIfUnavailable(false, "engine down", _ => null));
    }

    [Fact]
    public void ThrowIfUnavailable_WhenUnavailableAndRequired_ThrowsInvalidOperationWithReason()
    {
        var exception = Should.Throw<InvalidOperationException>(() =>
            ContainerTestGuard.ThrowIfUnavailable(false, "engine down", _ => "true"));

        exception.Message.ShouldContain("engine down");
    }

    [Theory]
    [InlineData("true", true)]
    [InlineData("True", true)]
    [InlineData("TRUE", true)]
    [InlineData("1", false)]
    [InlineData("yes", false)]
    [InlineData("", false)]
    [InlineData(null, false)]
    public void RequireContainersEnabled_OnlyLiteralTrueEnables(string? value, bool expected)
    {
        ContainerTestGuard.RequireContainersEnabled(_ => value).ShouldBe(expected);
    }
}
