using RegLink.Application.Models;
using RegLink.Domain.Entities;

namespace RegLink.Application.Services;

public interface ILinkService
{
    Task<IReadOnlyList<LinkListItem>> GetListAsync(bool includeArchived, string requestBaseUrl, CancellationToken cancellationToken = default);
    Task<RegistrationLink?> GetByIdAsync(int linkId, CancellationToken cancellationToken = default);
    Task<RegistrationLink?> GetBySlugAsync(string slug, CancellationToken cancellationToken = default);
    Task<(OperationResult Result, int? LinkId)> CreateAsync(LinkInput input, UploadFilePayload? banner, int adminId, string ipHash, CancellationToken cancellationToken = default);
    Task<OperationResult> UpdateAsync(int linkId, LinkInput input, UploadFilePayload? banner, int adminId, string ipHash, CancellationToken cancellationToken = default);
    Task<OperationResult> ExtendExpiryAsync(int linkId, DateTime newExpiresAtIst, int adminId, string ipHash, CancellationToken cancellationToken = default);
    Task<OperationResult> SetOpenStateAsync(int linkId, bool isOpen, int adminId, string ipHash, CancellationToken cancellationToken = default);
    Task<(OperationResult Result, int? NewLinkId)> DuplicateAsync(int linkId, int adminId, string ipHash, CancellationToken cancellationToken = default);
    Task<OperationResult> ArchiveAsync(int linkId, bool archive, int adminId, string ipHash, CancellationToken cancellationToken = default);
    Task<OperationResult> DeleteAsync(int linkId, int adminId, string ipHash, CancellationToken cancellationToken = default);
    string BuildPublicUrl(string slug, string requestBaseUrl);
    string BuildWhatsAppShareUrl(string title, DateTime expiresAtUtc, string publicUrl);
}
