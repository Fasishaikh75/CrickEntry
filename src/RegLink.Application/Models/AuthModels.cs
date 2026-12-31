using RegLink.Domain.Enums;

namespace RegLink.Application.Models;

public sealed record AuthenticatedUser(
    int AdminId,
    string Username,
    UserRole Role,
    bool MustChangePassword);

public sealed record LoginResult(
    bool Succeeded,
    AuthenticatedUser? User,
    string? ErrorMessage)
{
    public static LoginResult Success(AuthenticatedUser user) => new(true, user, null);
    public static LoginResult Fail(string message) => new(false, null, message);
}

public sealed record OperationResult(bool Succeeded, string? ErrorMessage = null)
{
    public static OperationResult Ok() => new(true);
    public static OperationResult Fail(string message) => new(false, message);
}
