using System.Text.RegularExpressions;

namespace RegLink.Domain.Helpers;

/// <summary>
/// Normalises Indian mobile numbers by stripping spaces, hyphens, +91/91 prefix, and leading 0,
/// and validates the 10-digit format ^[6-9][0-9]{9}$.
/// </summary>
public static partial class PhoneNormalizer
{
    public static string Normalize(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return string.Empty;
        }

        // Remove spaces, hyphens, parentheses, dots, and plus signs.
        var digits = NonDigitRegex().Replace(raw.Trim(), string.Empty);

        // Strip leading country code 91 (when length is 12) or leading 0 (when length is 11).
        if (digits.Length == 12 && digits.StartsWith("91", StringComparison.Ordinal))
        {
            digits = digits[2..];
        }
        else if (digits.Length == 11 && digits.StartsWith('0'))
        {
            digits = digits[1..];
        }

        return digits;
    }

    public static bool IsValidIndianMobile(string normalized) =>
        ValidMobileRegex().IsMatch(normalized);

    [GeneratedRegex(@"\D+")]
    private static partial Regex NonDigitRegex();

    [GeneratedRegex(@"^[6-9][0-9]{9}$")]
    private static partial Regex ValidMobileRegex();
}
