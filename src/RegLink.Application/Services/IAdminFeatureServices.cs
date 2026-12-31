using RegLink.Application.Models;
using RegLink.Domain.Enums;

namespace RegLink.Application.Services;

public interface IUserManagementService
{
    Task<IReadOnlyList<AdminUserListItem>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<(OperationResult Result, int? AdminId)> CreateAsync(CreateUserInput input, int actorAdminId, string ipHash, CancellationToken cancellationToken = default);
    Task<OperationResult> SetActiveAsync(int targetAdminId, bool isActive, int actorAdminId, string ipHash, CancellationToken cancellationToken = default);
    Task<OperationResult> UnlockAsync(int targetAdminId, int actorAdminId, string ipHash, CancellationToken cancellationToken = default);
    Task<OperationResult> ResetPasswordAsync(int targetAdminId, string newTempPassword, int actorAdminId, string ipHash, CancellationToken cancellationToken = default);
    Task<OperationResult> SetRoleAsync(int targetAdminId, UserRole role, int actorAdminId, string ipHash, CancellationToken cancellationToken = default);
}

public interface IPrivacyPurgeService
{
    /// <summary>Deletes all stored ID document files for a single link and nulls id_doc_path.</summary>
    Task<(OperationResult Result, int PurgedCount)> PurgeLinkIdDocsAsync(int linkId, int? actorAdminId, string ipHash, string reason, CancellationToken cancellationToken = default);

    /// <summary>Lazily purges expired links whose purge_docs_after_days threshold has passed.</summary>
    Task<int> RunLazyAutoPurgeAsync(string ipHash, CancellationToken cancellationToken = default);
}

public interface IDashboardService
{
    Task<DashboardViewModel> GetDashboardAsync(string requestBaseUrl, CancellationToken cancellationToken = default);
}

public interface ITurnstileVerifier
{
    bool IsEnabled { get; }
    string SiteKey { get; }
    Task<bool> VerifyAsync(string? token, string? remoteIp, CancellationToken cancellationToken = default);
}
