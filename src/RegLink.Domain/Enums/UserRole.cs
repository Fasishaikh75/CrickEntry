namespace RegLink.Domain.Enums;

public enum UserRole
{
    Admin = 1,
    Staff = 2
}

public static class UserRoleValues
{
    public const string Admin = "ADMIN";
    public const string Staff = "STAFF";

    public static string ToDbValue(this UserRole role) => role switch
    {
        UserRole.Admin => Admin,
        UserRole.Staff => Staff,
        _ => throw new ArgumentOutOfRangeException(nameof(role), role, "Unknown user role.")
    };

    public static UserRole Parse(string value) => value.ToUpperInvariant() switch
    {
        Admin => UserRole.Admin,
        Staff => UserRole.Staff,
        _ => throw new ArgumentException($"Unknown user role '{value}'.", nameof(value))
    };
}
