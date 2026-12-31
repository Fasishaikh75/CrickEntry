namespace RegLink.Domain.Enums;

public enum RegistrationStatus
{
    Pending = 1,
    Approved = 2,
    Rejected = 3
}

public static class RegistrationStatusValues
{
    public const string Pending = "PENDING";
    public const string Approved = "APPROVED";
    public const string Rejected = "REJECTED";

    public static string ToDbValue(this RegistrationStatus status) => status switch
    {
        RegistrationStatus.Pending => Pending,
        RegistrationStatus.Approved => Approved,
        RegistrationStatus.Rejected => Rejected,
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, "Unknown registration status.")
    };

    public static RegistrationStatus Parse(string value) => value.ToUpperInvariant() switch
    {
        Pending => RegistrationStatus.Pending,
        Approved => RegistrationStatus.Approved,
        Rejected => RegistrationStatus.Rejected,
        _ => throw new ArgumentException($"Unknown registration status '{value}'.", nameof(value))
    };
}
