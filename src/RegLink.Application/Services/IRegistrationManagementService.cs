using RegLink.Application.Models;
using RegLink.Domain.Entities;
using RegLink.Domain.Enums;

namespace RegLink.Application.Services;

public interface IRegistrationManagementService
{
    Task<RegistrationListResult?> GetListAsync(RegistrationFilterQuery query, CancellationToken cancellationToken = default);
    Task<(Registration? Entity, bool HasDuplicateJersey, int Age, IReadOnlyList<string> AvailableSizes, IReadOnlyList<string> AvailableCategories)?> GetDetailAsync(long registrationId, CancellationToken cancellationToken = default);
    Task<OperationResult> UpdateStatusAsync(long registrationId, RegistrationStatus newStatus, string? reason, int adminId, string ipHash, CancellationToken cancellationToken = default);
    Task<(OperationResult Result, int UpdatedCount)> BulkUpdateStatusAsync(int linkId, IReadOnlyCollection<long> ids, RegistrationStatus newStatus, string? reason, int adminId, string ipHash, CancellationToken cancellationToken = default);
    Task<OperationResult> EditAsync(long registrationId, RegistrationEditInput input, int adminId, string ipHash, CancellationToken cancellationToken = default);
    Task<OperationResult> SoftDeleteAsync(long registrationId, int adminId, string ipHash, CancellationToken cancellationToken = default);
}
