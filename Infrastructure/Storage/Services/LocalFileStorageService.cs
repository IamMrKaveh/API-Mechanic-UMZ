using Application.Media.Contracts;
using Application.Storage.Contracts;
using Infrastructure.Storage.Options;
using SharedKernel.Exceptions;

namespace Infrastructure.Storage.Services;

/// <summary>
/// Filesystem-backed storage for local development and e2e runs
/// (<c>Storage:Provider=Local</c>). Applies the same magic-byte and
/// antivirus scanning, safe server-generated names, and audit logging as
/// the S3 provider; only the persistence target differs. Point
/// <see cref="StorageOptions.LocalBasePath"/> under <c>wwwroot</c> and
/// <see cref="StorageOptions.BaseUrl"/> at the matching route to serve
/// uploads through static files.
/// </summary>
public sealed class LocalFileStorageService(
    IOptions<StorageOptions> options,
    IAuditService auditService,
    IFileScanningService fileScanningService,
    IFileMagicBytesValidator fileMagicBytesValidator) : IStorageService
{
    private readonly StorageOptions _options = options.Value;

    private string RootPath => string.IsNullOrWhiteSpace(_options.LocalBasePath)
        ? Path.Combine(Directory.GetCurrentDirectory(), "local-storage")
        : _options.LocalBasePath;

    public async Task<string> UploadAsync(
        Stream fileStream,
        string fileName,
        string contentType,
        string? folder = null,
        CancellationToken ct = default)
    {
        var safeFileName = StorageUploadHelper.BuildSafeFileName(fileName);
        var key = string.IsNullOrWhiteSpace(folder)
            ? $"{Guid.NewGuid()}/{safeFileName}"
            : $"{folder.Trim('/')}/{Guid.NewGuid()}/{safeFileName}";

        await using var buffer = await StorageUploadHelper.BufferAsync(fileStream, ct);

        var magicBytesAllowed = await fileMagicBytesValidator.IsAllowedAsync(buffer, contentType, ct);
        if (!magicBytesAllowed)
        {
            await auditService.LogSecurityEventAsync(
                "MaliciousUploadDetected",
                $"Rejected upload '{fileName}' (declared '{contentType}') due to magic-byte mismatch.",
                IpAddress.Unknown,
                null,
                ct);
            throw new DomainException("محتوای فایل با نوع اعلام‌شده مطابقت ندارد.");
        }

        var scan = await fileScanningService.ScanAsync(buffer, fileName, ct);
        if (!scan.IsClean)
        {
            await auditService.LogSecurityEventAsync(
                "MaliciousUploadDetected",
                $"Rejected upload '{fileName}' due to antivirus detection: threat='{scan.ThreatName}', engine='{scan.EngineMessage}'.",
                IpAddress.Unknown,
                null,
                ct);
            throw new DomainException("فایل ارسال‌شده به دلیل ملاحظات امنیتی رد شد.");
        }

        var fullPath = ResolveFullPath(key);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        await File.WriteAllBytesAsync(fullPath, buffer.ToArray(), ct);

        await auditService.LogSystemEventAsync(
            "FileUploaded",
            $"فایل '{fileName}' در فضای ذخیره‌سازی '{_options.Provider}' آپلود شد.",
            ct);

        return key;
    }

    public async Task<bool> DeleteAsync(string filePath, CancellationToken ct = default)
    {
        try
        {
            var fullPath = ResolveFullPath(filePath);
            if (File.Exists(fullPath))
            {
                File.Delete(fullPath);
            }
            return true;
        }
        catch (Exception ex)
        {
            await auditService.LogErrorAsync(
                $"Storage delete failed for '{filePath}': {ex.Message}", ct);
            return false;
        }
    }

    public Task<bool> ExistsAsync(string filePath, CancellationToken ct = default)
    {
        try
        {
            return Task.FromResult(File.Exists(ResolveFullPath(filePath)));
        }
        catch (DomainException)
        {
            return Task.FromResult(false);
        }
    }

    public string GetPublicUrl(string filePath)
    {
        if (string.IsNullOrWhiteSpace(filePath)) return string.Empty;
        return $"{_options.BaseUrl.TrimEnd('/')}/{filePath.TrimStart('/')}";
    }

    // Local files are served publicly through static files, so the
    // "presigned" URL is simply the public URL.
    public Task<string> GetPresignedUrlAsync(string filePath, TimeSpan expiry, CancellationToken ct = default)
        => Task.FromResult(GetPublicUrl(filePath));

    private string ResolveFullPath(string key)
    {
        var root = Path.GetFullPath(RootPath);
        var fullPath = Path.GetFullPath(Path.Combine(root, key.TrimStart('/')));
        if (!fullPath.StartsWith(root, StringComparison.OrdinalIgnoreCase))
        {
            throw new DomainException("مسیر فایل نامعتبر است.");
        }

        return fullPath;
    }
}
