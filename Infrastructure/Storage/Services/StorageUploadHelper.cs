namespace Infrastructure.Storage.Services;

/// <summary>
/// Shared upload plumbing for storage providers: server-generated safe file
/// names (the client-supplied name never reaches the storage key/URL) and
/// stream buffering so validators can scan without consuming the source.
/// </summary>
internal static class StorageUploadHelper
{
    private static readonly HashSet<string> AllowedExtensions =
        new(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg", ".jpeg", ".png", ".gif", ".webp", ".bmp", ".svg",
            ".pdf", ".csv", ".txt"
        };

    public static string BuildSafeFileName(string fileName)
    {
        var extension = Path.GetExtension(fileName ?? string.Empty);
        var safeExtension = AllowedExtensions.Contains(extension)
            ? extension.ToLowerInvariant()
            : ".bin";

        return $"{Guid.NewGuid()}{safeExtension}";
    }

    public static async Task<MemoryStream> BufferAsync(Stream source, CancellationToken ct)
    {
        if (source is MemoryStream existing && existing.CanSeek)
        {
            existing.Position = 0;
            return existing;
        }

        var buffer = new MemoryStream();
        if (source.CanSeek)
        {
            source.Position = 0;
        }
        await source.CopyToAsync(buffer, ct);
        buffer.Position = 0;
        return buffer;
    }
}
