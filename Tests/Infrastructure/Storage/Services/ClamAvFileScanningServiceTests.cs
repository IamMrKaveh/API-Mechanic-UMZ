using Application.Audit.Contracts;
using Infrastructure.Storage.Options;
using Infrastructure.Storage.Services;
using Microsoft.Extensions.Options;
using Tests.TestInfrastructure.Fakes;

namespace Tests.Infrastructure.Storage.Services;

public class ClamAvFileScanningServiceTests : HandlerTestBase
{
    private static IOptions<AntivirusOptions> Options(AntivirusOptions value) =>
        Microsoft.Extensions.Options.Options.Create(value);

    [Fact]
    public async Task ScanAsync_WhenAntivirusIsDisabled_ReturnsCleanWithoutContactingEngine()
    {
        var sut = new ClamAvFileScanningService(
            Options(new AntivirusOptions { IsEnabled = false }),
            AuditService);

        using var stream = new MemoryStream(new byte[] { 0x00, 0x01, 0x02 });

        var result = await sut.ScanAsync(stream, "any.bin");

        result.ShouldNotBeNull();
        result.IsClean.ShouldBeTrue();
        result.ThreatName.ShouldBeNull();
        result.EngineMessage.ShouldBeNull();
    }

    [Fact]
    public async Task ScanAsync_WhenAntivirusIsDisabled_DoesNotWriteToAuditService()
    {
        var sut = new ClamAvFileScanningService(
            Options(new AntivirusOptions { IsEnabled = false }),
            AuditService);

        using var stream = new MemoryStream(new byte[] { 0x00 });

        await sut.ScanAsync(stream, "any.bin");

        await AuditService.DidNotReceiveWithAnyArgs().LogErrorAsync(default!, default);
        await AuditService.DidNotReceiveWithAnyArgs().LogSecurityEventAsync(default!, default!, default!, default, default);
        await AuditService.DidNotReceiveWithAnyArgs().LogSystemEventAsync(default!, default!, default);
    }

    [Fact]
    public async Task ScanAsync_WhenAntivirusIsEnabledAndStreamIsNull_ThrowsArgumentNullException()
    {
        var sut = new ClamAvFileScanningService(
            Options(new AntivirusOptions
            {
                IsEnabled = true,
                Host = "127.0.0.1",
                Port = 3310,
                TimeoutSeconds = 1,
                ChunkSizeBytes = 1024,
                FailClosedOnEngineError = true
            }),
            AuditService);

        var ex = await Should.ThrowAsync<ArgumentNullException>(async () =>
            await sut.ScanAsync(null!, "any.bin"));

        ex.ParamName.ShouldBe("stream");
    }

    [Fact]
    public async Task ScanAsync_WhenAntivirusIsEnabledAndStreamIsNull_DoesNotWriteToAuditService()
    {
        var sut = new ClamAvFileScanningService(
            Options(new AntivirusOptions
            {
                IsEnabled = true,
                Host = "127.0.0.1",
                Port = 3310,
                TimeoutSeconds = 1,
                ChunkSizeBytes = 1024,
                FailClosedOnEngineError = true
            }),
            AuditService);

        await Should.ThrowAsync<ArgumentNullException>(async () =>
            await sut.ScanAsync(null!, "any.bin"));

        await AuditService.DidNotReceiveWithAnyArgs().LogErrorAsync(default!, default);
        await AuditService.DidNotReceiveWithAnyArgs().LogSecurityEventAsync(default!, default!, default!, default, default);
    }

    private static AntivirusOptions EnabledOptions(int port, bool failClosed) => new()
    {
        IsEnabled = true,
        Host = "127.0.0.1",
        Port = port,
        TimeoutSeconds = 5,
        ChunkSizeBytes = 1024,
        FailClosedOnEngineError = failClosed,
    };

    [Fact]
    public async Task ScanAsync_WhenEngineRespondsOk_ReturnsClean()
    {
        await using var server = new FakeClamAvServer { Response = "stream: OK" };
        var sut = new ClamAvFileScanningService(Options(EnabledOptions(server.Port, failClosed: true)), AuditService);

        using var stream = new MemoryStream(new byte[] { 0x01, 0x02, 0x03 });

        var result = await sut.ScanAsync(stream, "clean.bin");

        result.IsClean.ShouldBeTrue();
        result.ThreatName.ShouldBeNull();
    }

    [Fact]
    public async Task ScanAsync_WhenEngineFindsThreat_ReturnsInfectedWithThreatName()
    {
        await using var server = new FakeClamAvServer { Response = "stream: Eicar-Test-File FOUND" };
        var sut = new ClamAvFileScanningService(Options(EnabledOptions(server.Port, failClosed: true)), AuditService);

        using var stream = new MemoryStream(new byte[] { 0x01, 0x02, 0x03 });

        var result = await sut.ScanAsync(stream, "evil.bin");

        result.IsClean.ShouldBeFalse();
        result.ThreatName.ShouldBe("Eicar-Test-File");
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task ScanAsync_WhenEngineResponseIsUnexpected_RespectsFailClosedSetting(bool failClosed, bool expectedClean)
    {
        await using var server = new FakeClamAvServer { Response = "502 BAD RESPONSE" };
        var sut = new ClamAvFileScanningService(Options(EnabledOptions(server.Port, failClosed)), AuditService);

        using var stream = new MemoryStream(new byte[] { 0x01 });

        var result = await sut.ScanAsync(stream, "any.bin");

        result.IsClean.ShouldBe(expectedClean);
        if (!expectedClean)
            result.ThreatName.ShouldBe("ClamAV.EngineError");
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task ScanAsync_WhenEngineIsUnavailable_RespectsFailClosedSetting(bool failClosed, bool expectedClean)
    {
        await using var server = new FakeClamAvServer();
        var port = server.Port;
        await server.DisposeAsync();

        var sut = new ClamAvFileScanningService(Options(EnabledOptions(port, failClosed)), AuditService);

        using var stream = new MemoryStream(new byte[] { 0x01 });

        var result = await sut.ScanAsync(stream, "any.bin");

        result.IsClean.ShouldBe(expectedClean);
        if (!expectedClean)
            result.ThreatName.ShouldBe("ClamAV.Unavailable");
    }
}
