using Application.Storage.Contracts;
using Infrastructure.Storage.Options;
using Infrastructure.Storage.Services;
using SharedKernel.Exceptions;

namespace Tests.Infrastructure.Storage.Services;

public class LocalFileStorageServiceTests : HandlerTestBase, IDisposable
{
    private readonly IFileScanningService _scanner = Substitute.For<IFileScanningService>();
    private readonly IFileMagicBytesValidator _magicBytes = Substitute.For<IFileMagicBytesValidator>();
    private readonly string _rootPath =
        Path.Combine(Path.GetTempPath(), "local-storage-tests", Guid.NewGuid().ToString("N"));

    private readonly StorageOptions _options;

    public LocalFileStorageServiceTests()
    {
        _options = new StorageOptions
        {
            Provider = "Local",
            BucketName = "local-test",
            BaseUrl = "https://localhost:44318/uploads",
            Endpoint = "https://localhost:44318",
            AccessKey = "local",
            SecretKey = "local",
            Region = "local",
            ForcePathStyle = true,
            UseHttp = true,
            MaxFileSizeBytes = 10_485_760,
            LocalBasePath = _rootPath
        };

        _magicBytes.IsAllowedAsync(Arg.Any<Stream>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(true);
        _scanner.ScanAsync(Arg.Any<Stream>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(FileScanResult.Clean());
    }

    private LocalFileStorageService CreateSut() =>
        new(
            Microsoft.Extensions.Options.Options.Create(_options),
            AuditService,
            _scanner,
            _magicBytes);

    [Fact]
    public async Task UploadAsync_WritesFileUnderFolderWithServerGeneratedNameAndReturnsKey()
    {
        var sut = CreateSut();
        var content = new byte[] { 0x89, 0x50, 0x4E, 0x47 };

        var key = await sut.UploadAsync(
            new MemoryStream(content), "../../evil.png", "image/png", "product");

        key.ShouldStartWith("product/");
        key.ShouldEndWith(".png");
        key.ShouldNotContain("evil");

        var fullPath = Path.Combine(_rootPath, key.Replace('/', Path.DirectorySeparatorChar));
        File.Exists(fullPath).ShouldBeTrue();
        (await File.ReadAllBytesAsync(fullPath)).ShouldBe(content);

        await AuditService.Received(1).LogSystemEventAsync(
            "FileUploaded",
            Arg.Any<string>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UploadAsync_WhenMagicBytesReject_ThrowsDomainExceptionAndWritesNothing()
    {
        _magicBytes.IsAllowedAsync(Arg.Any<Stream>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(false);
        var sut = CreateSut();

        await Should.ThrowAsync<DomainException>(async () =>
            await sut.UploadAsync(new MemoryStream(new byte[] { 1 }), "spoofed.png", "image/png"));

        Directory.Exists(_rootPath).ShouldBeFalse();
    }

    [Fact]
    public async Task UploadAsync_WhenScanInfected_ThrowsDomainExceptionAndWritesNothing()
    {
        _scanner.ScanAsync(Arg.Any<Stream>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(FileScanResult.Infected("EICAR-Test-Signature", "stream: EICAR FOUND"));
        var sut = CreateSut();

        await Should.ThrowAsync<DomainException>(async () =>
            await sut.UploadAsync(new MemoryStream(new byte[] { 1 }), "evil.png", "image/png"));

        Directory.Exists(_rootPath).ShouldBeFalse();
    }

    [Fact]
    public async Task DeleteAsync_RemovesUploadedFile_AndExistsAsyncReflectsIt()
    {
        var sut = CreateSut();
        var key = await sut.UploadAsync(
            new MemoryStream(new byte[] { 1, 2, 3 }), "a.png", "image/png", "product");

        (await sut.ExistsAsync(key)).ShouldBeTrue();
        (await sut.DeleteAsync(key)).ShouldBeTrue();
        (await sut.ExistsAsync(key)).ShouldBeFalse();
    }

    [Fact]
    public async Task ExistsAsync_WithTraversalKey_ReturnsFalse()
    {
        var sut = CreateSut();

        (await sut.ExistsAsync("../outside.txt")).ShouldBeFalse();
    }

    [Fact]
    public void GetPublicUrl_JoinsBaseUrlAndKey()
    {
        var sut = CreateSut();

        sut.GetPublicUrl("product/g/a.png")
            .ShouldBe("https://localhost:44318/uploads/product/g/a.png");
        sut.GetPublicUrl("").ShouldBeEmpty();
    }

    public void Dispose()
    {
        if (Directory.Exists(_rootPath))
        {
            Directory.Delete(_rootPath, recursive: true);
        }
    }
}
