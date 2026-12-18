using System.Text.RegularExpressions;

namespace CampusMaintenance.Api.Services;

public sealed record StoredAttachment(string StorageKey, string MediaType, long FileSize);

/// <summary>
/// Private scoped photo storage outside web root with strict magic-byte validation (JPEG/PNG/WebP).
/// Adapted from DormFix's IncidentAttachmentStorage (video/parking storage removed per PRD scope).
/// </summary>
public sealed class RequestAttachmentStorage
{
    public const long MaximumImageBytes = 5 * 1024 * 1024;
    public const long MaximumTotalRequestBytes = 15 * 1024 * 1024;
    public const int MaximumAttachmentCount = 3;

    private static readonly Regex StorageKeyPattern = new(
        "^[0-9]{4}/[0-9]{2}/[0-9]{2}/[a-f0-9]{32}\\.(jpg|png|webp)$",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    private readonly string _root;

    public RequestAttachmentStorage(IWebHostEnvironment environment, IConfiguration configuration)
    {
        var configuredPath = configuration["Storage:AttachmentsPath"];
        _root = Path.GetFullPath(string.IsNullOrWhiteSpace(configuredPath)
            ? Path.Combine(environment.ContentRootPath, "App_Data", "request-attachments")
            : Path.IsPathRooted(configuredPath) ? configuredPath : Path.Combine(environment.ContentRootPath, configuredPath));
    }

    public static async Task ValidateBatchAsync(IReadOnlyCollection<IFormFile> files, CancellationToken cancellationToken)
    {
        if (files.Count > MaximumAttachmentCount)
            throw new InvalidDataException($"Tối đa {MaximumAttachmentCount} ảnh đính kèm cho mỗi lần tải lên.");

        if (files.Sum(file => file.Length) > MaximumTotalRequestBytes)
            throw new InvalidDataException("Tổng dung lượng ảnh đính kèm không được vượt quá 15 MB.");

        foreach (var file in files)
        {
            if (file.Length <= 0 || file.Length > MaximumImageBytes)
                throw new InvalidDataException("Mỗi ảnh phải có dung lượng từ 1 byte đến 5 MB.");

            await using var input = file.OpenReadStream();
            var header = new byte[16];
            var read = await input.ReadAsync(header.AsMemory(), cancellationToken);
            var (mediaType, _) = IdentifyImage(header.AsSpan(0, read));
            if (mediaType is null)
                throw new InvalidDataException("Chỉ chấp nhận tệp ảnh hợp lệ định dạng JPEG, PNG hoặc WebP.");
        }
    }

    public async Task<StoredAttachment> SaveAsync(IFormFile file, CancellationToken cancellationToken)
    {
        if (file.Length <= 0 || file.Length > MaximumImageBytes)
            throw new InvalidDataException("Mỗi ảnh phải có dung lượng từ 1 byte đến 5 MB.");

        await using var input = file.OpenReadStream();
        var header = new byte[16];
        var read = await input.ReadAsync(header.AsMemory(), cancellationToken);
        var (mediaType, extension) = IdentifyImage(header.AsSpan(0, read));
        if (mediaType is null || extension is null)
            throw new InvalidDataException("Chỉ chấp nhận tệp ảnh hợp lệ định dạng JPEG, PNG hoặc WebP.");

        input.Position = 0;
        var date = DateTime.UtcNow;
        var relativeKey = $"{date:yyyy/MM/dd}/{Guid.NewGuid():N}.{extension}";
        var fullPath = ResolvePath(relativeKey);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        await using (var output = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, FileOptions.Asynchronous))
        {
            await input.CopyToAsync(output, cancellationToken);
        }

        return new StoredAttachment(relativeKey, mediaType, file.Length);
    }

    public Stream? OpenRead(string storageKey)
    {
        var path = ResolvePath(storageKey);
        return File.Exists(path)
            ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, FileOptions.Asynchronous | FileOptions.SequentialScan)
            : null;
    }

    public void Delete(string storageKey)
    {
        try
        {
            var path = ResolvePath(storageKey);
            if (File.Exists(path)) File.Delete(path);
        }
        catch
        {
            // Best-effort cleanup
        }
    }

    private string ResolvePath(string storageKey)
    {
        if (!StorageKeyPattern.IsMatch(storageKey))
            throw new InvalidDataException("Mã lưu trữ tệp đính kèm không hợp lệ.");

        var path = Path.GetFullPath(Path.Combine(_root, storageKey.Replace('/', Path.DirectorySeparatorChar)));
        if (!path.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Đường dẫn tệp nằm ngoài thư mục lưu trữ.");

        return path;
    }

    public static (string? MediaType, string? Extension) IdentifyImage(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
            return ("image/jpeg", "jpg");
        if (bytes.Length >= 8 && bytes[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
            return ("image/png", "png");
        if (bytes.Length >= 12 && bytes[..4].SequenceEqual("RIFF"u8) && bytes[8..12].SequenceEqual("WEBP"u8))
            return ("image/webp", "webp");
        return (null, null);
    }
}
