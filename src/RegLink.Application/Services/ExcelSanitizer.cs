namespace RegLink.Application.Services;

/// <summary>
/// Prevents Excel formula injection (OWASP CSV/Spreadsheet Injection)
/// by prefixing text values starting with =, +, -, @, tab, or CR with an apostrophe.
/// </summary>
public static class ExcelSanitizer
{
    private static readonly char[] DangerousPrefixes = ['=', '+', '-', '@', '\t', '\r'];

    public static string Sanitize(string? value)
    {
        if (string.IsNullOrEmpty(value))
        {
            return string.Empty;
        }

        return DangerousPrefixes.Contains(value[0]) ? $"'{value}" : value;
    }

    public static string SafeFileNamePart(string? raw, int maxLen = 40)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return "Tournament";
        }

        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string(raw
            .Trim()
            .Select(c => invalid.Contains(c) || char.IsWhiteSpace(c) ? '_' : c)
            .ToArray());

        while (cleaned.Contains("__", StringComparison.Ordinal))
        {
            cleaned = cleaned.Replace("__", "_", StringComparison.Ordinal);
        }

        cleaned = cleaned.Trim('_');
        if (cleaned.Length == 0)
        {
            return "Tournament";
        }

        return cleaned.Length > maxLen ? cleaned[..maxLen] : cleaned;
    }
}
