using Application.Storage.Contracts;

namespace Tests.TestInfrastructure.Fakes;

public sealed class FakeFileScanningService : IFileScanningService
{
    public FileScanResult Result { get; set; } = FileScanResult.Clean();

    public List<string> ScannedFileNames { get; } = [];

    public Task<FileScanResult> ScanAsync(Stream stream, string fileName, CancellationToken ct = default)
    {
        ScannedFileNames.Add(fileName);
        return Task.FromResult(Result);
    }
}
