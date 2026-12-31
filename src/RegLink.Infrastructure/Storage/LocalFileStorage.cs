using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RegLink.Application.Common;
using RegLink.Application.Models;
using RegLink.Application.Services;

namespace RegLink.Infrastructure.Storage;

/// <summary>
/// Stores uploads outside wwwroot using GUID filenames, extension allow-lists,
/// magic-byte verification, size limits, and path-traversal checks.
/// </summary>
public sealed class LocalFileStorage(
    IOptions<StorageOptions> options,
    ILogger<LocalFileStorage> logger) : IFileStorageService
{
    private readonly StorageOptions _options = options.Value;

    private static readonly string[] ImageExtensions = [".jpg", ".jpeg", ".png", ".webp"];
    private static readonly string[] IdDocExtensions = [".jpg", ".jpeg", ".png", ".webp", ".pdf"];

    public async Task<SavedFileResult> SaveAsync(
        UploadFilePayload file,
        UploadCategory category,
        CancellationToken cancellationToken = default)
    {
        if (file.Length <= 0)
        {
            return SavedFileResult.Fail("Uploaded file is empty.");
        }

        var maxBytes = category switch
        {
            UploadCategory.Banner => _options.MaxBannerBytes,
            UploadCategory.Photo => _options.MaxPhotoBytes,
            UploadCategory.IdDocument => _options.MaxIdDocBytes,
            _ => throw new ArgumentOutOfRangeException(nameof(category))
        };

        if (file.Length > maxBytes)
        {
            var mb = Math.Round(maxBytes / (1024d * 1024d), 1);
            return SavedFileResult.Fail($"File exceeds maximum allowed size of {mb} MB.");
        }

        var ext = Path.GetExtension(file.OriginalFileName ?? string.Empty).ToLowerInvariant();
        var allowed = category == UploadCategory.IdDocument ? IdDocExtensions : ImageExtensions;
        if (!allowed.Contains(ext))
        {
            var allowedText = string.Join(", ", allowed.Select(e => e.TrimStart('.').ToUpperInvariant()));
            return SavedFileResult.Fail($"Invalid file type. Allowed: {allowedText}.");
        }

        var header = new byte[12];
        if (file.Content.CanSeek)
        {
            file.Content.Position = 0;
        }
        var bytesRead = await file.Content.ReadAsync(header.AsMemory(0, header.Length), cancellationToken);
        if (!MatchesMagicBytes(header.AsSpan(0, bytesRead), ext))
        {
            return SavedFileResult.Fail("File content does not match the allowed image/document format.");
        }

        if (file.Content.CanSeek)
        {
            file.Content.Position = 0;
        }

        // Normalize .jpeg to .jpg
        var storedExt = ext == ".jpeg" ? ".jpg" : ext;
        var subFolder = GetSubFolder(category);
        var baseDir = GetBaseDirectory();
        var targetDir = Path.Combine(baseDir, subFolder);
        Directory.CreateDirectory(targetDir);

        var fileName = $"{Guid.NewGuid():N}{storedExt}";
        var fullPath = Path.Combine(targetDir, fileName);

        await using (var dest = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, true))
        {
            if (file.Content.CanSeek)
            {
                await file.Content.CopyToAsync(dest, cancellationToken);
            }
            else
            {
                await dest.WriteAsync(header.AsMemory(0, bytesRead), cancellationToken);
                await file.Content.CopyToAsync(dest, cancellationToken);
            }
        }

        var relativePath = $"{subFolder}/{fileName}";
        return SavedFileResult.Ok(relativePath);
    }

    public string? ResolveAbsolutePath(string? relativePath, UploadCategory expectedCategory)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            return null;
        }

        var normalized = relativePath.Replace('\\', '/').TrimStart('/');
        var expectedPrefix = GetSubFolder(expectedCategory) + "/";
        if (!normalized.StartsWith(expectedPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        var baseDir = Path.GetFullPath(GetBaseDirectory());
        var expectedDir = Path.GetFullPath(Path.Combine(baseDir, GetSubFolder(expectedCategory)));
        var candidate = Path.GetFullPath(Path.Combine(baseDir, normalized.Replace('/', Path.DirectorySeparatorChar)));

        if (!candidate.StartsWith(expectedDir + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return candidate;
    }

    public void TryDelete(string? relativePath, UploadCategory expectedCategory)
    {
        var fullPath = ResolveAbsolutePath(relativePath, expectedCategory);
        if (fullPath is null)
        {
            return;
        }

        try
        {
            if (File.Exists(fullPath))
            {
                File.Delete(fullPath);
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to delete stored file for category {Category}.", expectedCategory);
        }
    }

    public string GetContentType(string relativePath)
    {
        var ext = Path.GetExtension(relativePath).ToLowerInvariant();
        return ext switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".webp" => "image/webp",
            ".pdf" => "application/pdf",
            _ => "application/octet-stream"
        };
    }

    private string GetBaseDirectory()
    {
        if (string.IsNullOrWhiteSpace(_options.UploadDir))
        {
            throw new InvalidOperationException("Storage:UploadDir (or UPLOAD_DIR) is not configured.");
        }

        return _options.UploadDir;
    }

    private static string GetSubFolder(UploadCategory category) => category switch
    {
        UploadCategory.Banner => "banners",
        UploadCategory.Photo => "photos",
        UploadCategory.IdDocument => "iddocs",
        _ => throw new ArgumentOutOfRangeException(nameof(category))
    };

    private static bool MatchesMagicBytes(ReadOnlySpan<byte> header, string ext)
    {
        return ext switch
        {
            // JPEG: FF D8 FF
            ".jpg" or ".jpeg" => header.Length >= 3 &&
                                 header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF,

            // PNG: 89 50 4E 47 0D 0A 1A 0A
            ".png" => header.Length >= 8 &&
                      header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47 &&
                      header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A,

            // WEBP: "RIFF"...."WEBP"
            ".webp" => header.Length >= 12 &&
                       header[0] == (byte)'R' && header[1] == (byte)'I' && header[2] == (byte)'F' && header[3] == (byte)'F' &&
                       header[8] == (byte)'W' && header[9] == (byte)'E' && header[10] == (byte)'B' && header[11] == (byte)'P',

            // PDF: "%PDF-"
            ".pdf" => header.Length >= 5 &&
                      header[0] == (byte)'%' && header[1] == (byte)'P' && header[2] == (byte)'D' && header[3] == (byte)'F' && header[4] == (byte)'-',

            _ => false
        };
    }
}
