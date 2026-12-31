namespace RegLink.Application.Common;

public sealed class StorageOptions
{
    public const string SectionName = "Storage";

    /// <summary>Absolute directory path OUTSIDE wwwroot for uploaded files.</summary>
    public string UploadDir { get; set; } = string.Empty;

    /// <summary>Absolute directory path for ASP.NET Core Data Protection keys.</summary>
    public string DataProtectionKeysDir { get; set; } = string.Empty;

    /// <summary>Maximum allowed photo size in bytes (default 3 MB).</summary>
    public long MaxPhotoBytes { get; set; } = 3 * 1024 * 1024;

    /// <summary>Maximum allowed ID document size in bytes (default 5 MB).</summary>
    public long MaxIdDocBytes { get; set; } = 5 * 1024 * 1024;

    /// <summary>Maximum allowed banner image size in bytes (default 2 MB).</summary>
    public long MaxBannerBytes { get; set; } = 2 * 1024 * 1024;
}

public sealed class SecurityOptions
{
    public const string SectionName = "Security";

    /// <summary>Random secret salt used to hash IP addresses (never store raw IPs).</summary>
    public string IpHashSalt { get; set; } = string.Empty;

    /// <summary>Failed logins before lockout.</summary>
    public int MaxFailedLoginAttempts { get; set; } = 5;

    /// <summary>Account lockout duration in minutes.</summary>
    public int LockoutMinutes { get; set; } = 15;
}

public sealed class RegistrationOptions
{
    public const string SectionName = "Registration";

    /// <summary>Grace window (seconds) after expiry for forms loaded before expiry.</summary>
    public int ExpiryGraceSeconds { get; set; } = 120;

    /// <summary>Minimum elapsed seconds between GET form load and POST (bot check).</summary>
    public int MinFormFillSeconds { get; set; } = 3;

    /// <summary>Public base URL for generating share links and QR codes (e.g., https://reg.example.com).</summary>
    public string BaseUrl { get; set; } = string.Empty;
}

public sealed class SeedAdminOptions
{
    public const string SectionName = "SeedAdmin";

    public string Username { get; set; } = string.Empty;
    public string InitialPassword { get; set; } = string.Empty;
}

public sealed class TurnstileOptions
{
    public const string SectionName = "Turnstile";

    public bool Enabled { get; set; }
    public string SiteKey { get; set; } = string.Empty;
    public string SecretKey { get; set; } = string.Empty;
}
