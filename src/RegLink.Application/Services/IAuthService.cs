using RegLink.Application.Models;

namespace RegLink.Application.Services;

public interface IAuthService
{
    Task<LoginResult> AuthenticateAsync(
        string username,
        string password,
        string ipHash,
        CancellationToken cancellationToken = default);

    Task<OperationResult> ChangePasswordAsync(
        int adminId,
        string currentPassword,
        string newPassword,
        string ipHash,
        CancellationToken cancellationToken = default);

    Task<bool> MustChangePasswordAsync(int adminId, CancellationToken cancellationToken = default);

    Task<bool> IsUserActiveAsync(int adminId, CancellationToken cancellationToken = default);
}
