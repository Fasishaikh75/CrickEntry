using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RegLink.Application.Common;
using RegLink.Application.Models;
using RegLink.Application.Services;
using RegLink.Infrastructure.Storage;

namespace RegLink.UnitTests;

public sealed class FileStorageSecurityTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"reglink_test_{Guid.NewGuid():N}");

    private LocalFileStorage CreateStorage() => new(
        Options.Create(new StorageOptions { UploadDir = _tempDir }),
        NullLogger<LocalFileStorage>.Instance);

    [Fact]
    public async Task SaveAsync_RejectsRenamedExecutableAsJpg()
    {
        var storage = CreateStorage();
        // Windows MZ executable header disguised as .jpg
        var fakeExeBytes = new byte[] { 0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00, 0x00, 0x00, 0x04, 0x00, 0x00, 0x00 };
        using var ms = new MemoryStream(fakeExeBytes);

        var result = await storage.SaveAsync(new UploadFilePayload(ms, "malware.jpg", fakeExeBytes.Length), UploadCategory.Photo);
        Assert.False(result.Succeeded);
        Assert.Null(result.RelativePath);
    }

    [Fact]
    public async Task SaveAsync_AcceptsValidJpegAndStoresWithGuidName()
    {
        var storage = CreateStorage();
        var validJpeg = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, 0x4A, 0x46, 0x49, 0x46, 0x00, 0x01 };
        using var ms = new MemoryStream(validJpeg);

        var result = await storage.SaveAsync(new UploadFilePayload(ms, "../../evil name.jpeg", validJpeg.Length), UploadCategory.Photo);
        Assert.True(result.Succeeded, result.ErrorMessage);
        Assert.StartsWith("photos/", result.RelativePath);
        Assert.EndsWith(".jpg", result.RelativePath);
        Assert.DoesNotContain("evil", result.RelativePath);

        var fullPath = storage.ResolveAbsolutePath(result.RelativePath, UploadCategory.Photo);
        Assert.NotNull(fullPath);
        Assert.True(File.Exists(fullPath));
    }

    [Fact]
    public void ResolveAbsolutePath_BlocksTraversalAndCrossCategoryAccess()
    {
        var storage = CreateStorage();
        Assert.Null(storage.ResolveAbsolutePath("photos/../../secret.txt", UploadCategory.Photo));
        Assert.Null(storage.ResolveAbsolutePath("iddocs/abc.pdf", UploadCategory.Photo));
        Assert.Null(storage.ResolveAbsolutePath("photos/abc.jpg", UploadCategory.IdDocument));
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
