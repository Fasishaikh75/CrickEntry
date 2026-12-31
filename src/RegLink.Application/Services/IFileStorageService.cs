using RegLink.Application.Models;

namespace RegLink.Application.Services;

public enum UploadCategory
{
    Banner = 1,
    Photo = 2,
    IdDocument = 3
}

public interface IFileStorageService
{
    Task<SavedFileResult> SaveAsync(
        UploadFilePayload file,
        UploadCategory category,
        CancellationToken cancellationToken = default);

    string? ResolveAbsolutePath(string? relativePath, UploadCategory expectedCategory);

    void TryDelete(string? relativePath, UploadCategory expectedCategory);

    string GetContentType(string relativePath);
}
