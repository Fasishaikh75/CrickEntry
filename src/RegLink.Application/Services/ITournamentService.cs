using RegLink.Application.Models;
using RegLink.Domain.Entities;

namespace RegLink.Application.Services;

public interface ITournamentService
{
    Task<IReadOnlyList<TournamentListItem>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<Tournament?> GetByIdAsync(int id, CancellationToken cancellationToken = default);
    Task<(OperationResult Result, int? TournamentId)> CreateAsync(TournamentInput input, UploadFilePayload? logo, int adminId, string ipHash, CancellationToken cancellationToken = default);
    Task<OperationResult> UpdateAsync(int id, TournamentInput input, UploadFilePayload? logo, int adminId, string ipHash, CancellationToken cancellationToken = default);
    Task<OperationResult> DeleteAsync(int id, int adminId, string ipHash, CancellationToken cancellationToken = default);
}
