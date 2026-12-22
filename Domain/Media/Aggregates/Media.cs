using Domain.Media.Enums;
using Domain.Media.Events;
using Domain.Media.ValueObjects;
using Domain.User.ValueObjects;

namespace Domain.Media.Aggregates;

public class Media : AggregateRoot<MediaId>, IAuditable, IActivatable, ISoftDeletable
{
    private const int MaxAltTextLength = 500;

    public FilePath Path { get; private set; } = null!;
    public FileSize Size { get; private set; } = null!;
    public string FileType { get; private set; } = null!;
    public string EntityType { get; private set; } = null!;
    public Guid EntityId { get; private set; }
    public int SortOrder { get; private set; }
    public bool IsPrimary { get; private set; }
    public string? AltText { get; private set; }
    public MediaScanStatus ScanStatus { get; private set; } = MediaScanStatus.Clean;
    public bool IsActive { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    public string FilePath => Path.Value;
    public string FileName => Path.FileName;
    public string Extension => Path.Extension;
    public long FileSize => Size.Bytes;

    public bool IsDeleted { get; private set; }
    public DateTime? DeletedAt { get; private set; }
    public Guid? DeletedBy { get; private set; }

    private Media()
    { }

    private Media(
        MediaId id,
        FilePath path,
        FileSize size,
        string fileType,
        string entityType,
        Guid entityId,
        int sortOrder,
        bool isPrimary,
        string? altText,
        DateTime? createdAt = null) : base(id)
    {
        Path = path;
        Size = size;
        FileType = fileType;
        EntityType = entityType;
        EntityId = entityId;
        SortOrder = sortOrder;
        IsPrimary = isPrimary;
        AltText = altText;
        IsActive = true;
        CreatedAt = createdAt ?? DateTime.UtcNow;

        RaiseDomainEvent(new MediaCreatedEvent(id, entityType, entityId));
    }

    public static Media Create(
        string filePath,
        string fileName,
        string fileType,
        long fileSize,
        string entityType,
        Guid entityId,
        int sortOrder = 0,
        bool isPrimary = false,
        string? altText = null,
        DateTime? createdAt = null)
    {
        Guard.Against.NullOrWhiteSpace(fileType, nameof(fileType));
        Guard.Against.NullOrWhiteSpace(entityType, nameof(entityType));
        Guard.Against.NullOrWhiteSpace(entityId.ToString(), nameof(entityId));

        ValidateFileType(fileType);
        ValidateSortOrder(sortOrder);
        ValidateAltText(altText);

        var normalizedFileType = fileType.Trim().ToLowerInvariant();

        var path = SharedKernel.ValueObjects.FilePath.CreateForUpload(
            GetDirectoryFromPath(filePath),
            fileName);
        var size = SharedKernel.ValueObjects.FileSize.Create(fileSize);

        return new Media(
            MediaId.NewId(),
            path,
            size,
            normalizedFileType,
            entityType.Trim(),
            entityId,
            sortOrder,
            isPrimary,
            altText?.Trim(),
            createdAt);
    }

    public void UpdateSortOrder(int sortOrder)
    {
        ValidateSortOrder(sortOrder);
        SortOrder = sortOrder;
        UpdatedAt = DateTime.UtcNow;
    }

    public void SetAsPrimary()
    {
        EnsureActive();

        if (IsPrimary) return;

        IsPrimary = true;
        UpdatedAt = DateTime.UtcNow;

        RaiseDomainEvent(new MediaSetAsPrimaryEvent(Id, EntityType, EntityId));
    }

    public void RemovePrimary()
    {
        if (!IsPrimary) return;

        IsPrimary = false;
        UpdatedAt = DateTime.UtcNow;
    }

    public void RequestDeletion(UserId? deletedBy = null)
    {
        if (IsDeleted) return;

        var now = DateTime.UtcNow;

        IsActive = false;
        IsPrimary = false;
        IsDeleted = true;
        DeletedAt = now;
        DeletedBy = deletedBy?.Value;
        UpdatedAt = now;

        RaiseDomainEvent(new MediaDeletedEvent(Id, EntityType, EntityId, deletedBy));
    }

    public bool CanBeSetAsPrimary() => IsActive && !IsPrimary && !IsDeleted;

    public void MarkScanStatus(MediaScanStatus status)
    {
        if (ScanStatus == status) return;

        ScanStatus = status;
        UpdatedAt = DateTime.UtcNow;
    }

    private void EnsureActive()
    {
        if (IsDeleted)
            throw new DomainException("رسانه حذف شده است.");

        if (!IsActive)
            throw new DomainException("رسانه غیرفعال است.");
    }

    private static string GetDirectoryFromPath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
            return string.Empty;

        var normalized = path.Trim().Replace('\\', '/').TrimStart('/');
        var lastSlash = normalized.LastIndexOf('/');
        return lastSlash >= 0 ? normalized.Substring(0, lastSlash) : string.Empty;
    }

    private static void ValidateFileType(string fileType)
    {
        if (string.IsNullOrWhiteSpace(fileType))
            throw new DomainException("نوع فایل الزامی است.");
    }

    private static void ValidateSortOrder(int sortOrder)
    {
        if (sortOrder < 0)
            throw new DomainException("ترتیب نمایش نمی‌تواند منفی باشد.");
    }

    private static void ValidateAltText(string? altText)
    {
        if (!string.IsNullOrWhiteSpace(altText) && altText.Length > MaxAltTextLength)
            throw new DomainException($"متن جایگزین نمی‌تواند بیش از {MaxAltTextLength} کاراکتر باشد.");
    }
}