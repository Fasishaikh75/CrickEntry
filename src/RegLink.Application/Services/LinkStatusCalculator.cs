using System.Globalization;
using System.Text.Json;
using RegLink.Application.Models;
using RegLink.Domain.Enums;

namespace RegLink.Application.Services;

/// <summary>
/// Pure business logic for link status, expiry (with grace window), time-left label,
/// and parsing/formatting age categories and T-shirt sizes.
/// </summary>
public static class LinkStatusCalculator
{
    public static readonly string[] DefaultTshirtSizes = ["XS", "S", "M", "L", "XL", "XXL", "3XL"];

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public static LinkStatus ComputeStatus(
        bool isOpen,
        DateTime? opensAtUtc,
        DateTime expiresAtUtc,
        int? maxRegistrations,
        int activeRegistrationCount,
        DateTime utcNow)
    {
        if (!isOpen)
        {
            return LinkStatus.Closed;
        }

        if (opensAtUtc.HasValue && utcNow < opensAtUtc.Value)
        {
            return LinkStatus.Upcoming;
        }

        if (utcNow >= expiresAtUtc)
        {
            return LinkStatus.Expired;
        }

        if (maxRegistrations.HasValue && activeRegistrationCount >= maxRegistrations.Value)
        {
            return LinkStatus.Full;
        }

        return LinkStatus.Open;
    }

    /// <summary>
    /// Determines whether a POST submission may be accepted, respecting the configurable grace window
    /// ONLY when the form was legitimately opened before expiry.
    /// </summary>
    public static bool CanAcceptSubmission(
        bool isOpen,
        DateTime? opensAtUtc,
        DateTime expiresAtUtc,
        int? maxRegistrations,
        int activeRegistrationCount,
        DateTime utcNow,
        DateTime? formLoadedAtUtc,
        int expiryGraceSeconds)
    {
        if (!isOpen)
        {
            return false;
        }

        if (opensAtUtc.HasValue && utcNow < opensAtUtc.Value)
        {
            return false;
        }

        if (maxRegistrations.HasValue && activeRegistrationCount >= maxRegistrations.Value)
        {
            return false;
        }

        if (utcNow < expiresAtUtc)
        {
            return true;
        }

        if (expiryGraceSeconds > 0 &&
            formLoadedAtUtc.HasValue &&
            formLoadedAtUtc.Value < expiresAtUtc &&
            utcNow < expiresAtUtc.AddSeconds(expiryGraceSeconds))
        {
            return true;
        }

        return false;
    }

    public static string FormatTimeLeft(LinkStatus status, DateTime? opensAtUtc, DateTime expiresAtUtc, DateTime utcNow)
    {
        if (status == LinkStatus.Closed) return "Closed";
        if (status == LinkStatus.Expired) return "Expired";
        if (status == LinkStatus.Full) return "Full";

        var target = status == LinkStatus.Upcoming && opensAtUtc.HasValue
            ? opensAtUtc.Value
            : expiresAtUtc;

        var remaining = target - utcNow;
        if (remaining <= TimeSpan.Zero)
        {
            return status == LinkStatus.Upcoming ? "Opening now" : "Expired";
        }

        var prefix = status == LinkStatus.Upcoming ? "Opens in " : "";
        if (remaining.TotalDays >= 1)
        {
            return $"{prefix}{(int)remaining.TotalDays}d {remaining.Hours}h";
        }

        if (remaining.TotalHours >= 1)
        {
            return $"{prefix}{(int)remaining.TotalHours}h {remaining.Minutes}m";
        }

        return $"{prefix}{Math.Max(1, remaining.Minutes)}m";
    }

    /// <summary>
    /// Parses lines like:
    ///   Open
    ///   Under-19: 8-19
    ///   Senior: 20+
    ///   Junior: -16
    /// </summary>
    public static (bool Ok, List<AgeCategoryRule> Rules, string? Error) ParseAgeCategories(string? raw)
    {
        var rules = new List<AgeCategoryRule>();
        if (string.IsNullOrWhiteSpace(raw))
        {
            return (true, rules, null);
        }

        var lines = raw.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        foreach (var line in lines)
        {
            var colonIdx = line.IndexOf(':', StringComparison.Ordinal);
            if (colonIdx < 0)
            {
                if (line.Length > 60)
                {
                    return (false, rules, $"Age category name '{line}' is too long (max 60 chars).");
                }
                rules.Add(new AgeCategoryRule { Name = line });
                continue;
            }

            var name = line[..colonIdx].Trim();
            var spec = line[(colonIdx + 1)..].Trim();
            if (name.Length == 0 || name.Length > 60)
            {
                return (false, rules, $"Invalid age category name in line '{line}'.");
            }

            int? minAge = null;
            int? maxAge = null;
            if (spec.Length > 0)
            {
                if (spec.EndsWith('+'))
                {
                    if (!int.TryParse(spec[..^1].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var min) || min < 1 || min > 100)
                    {
                        return (false, rules, $"Invalid minimum age in line '{line}'.");
                    }
                    minAge = min;
                }
                else if (spec.StartsWith('-'))
                {
                    if (!int.TryParse(spec[1..].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var max) || max < 1 || max > 100)
                    {
                        return (false, rules, $"Invalid maximum age in line '{line}'.");
                    }
                    maxAge = max;
                }
                else if (spec.Contains('-'))
                {
                    var parts = spec.Split('-', 2, StringSplitOptions.TrimEntries);
                    if (!int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var min) ||
                        !int.TryParse(parts[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var max) ||
                        min < 1 || max > 100 || min > max)
                    {
                        return (false, rules, $"Invalid age range in line '{line}'. Use format like 'Under-19: 8-19'.");
                    }
                    minAge = min;
                    maxAge = max;
                }
                else
                {
                    return (false, rules, $"Could not parse age range in line '{line}'. Examples: 'Open', 'Under-19: 8-19', 'Senior: 20+'.");
                }
            }

            rules.Add(new AgeCategoryRule { Name = name, MinAge = minAge, MaxAge = maxAge });
        }

        if (rules.Select(r => r.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count() != rules.Count)
        {
            return (false, rules, "Duplicate age category names are not allowed.");
        }

        return (true, rules, null);
    }

    public static string SerializeAgeCategories(IEnumerable<AgeCategoryRule> rules) =>
        JsonSerializer.Serialize(rules, JsonOptions);

    public static List<AgeCategoryRule> DeserializeAgeCategories(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<AgeCategoryRule>>(json, JsonOptions) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    public static string FormatAgeCategoriesRaw(string? json)
    {
        var rules = DeserializeAgeCategories(json);
        var lines = rules.Select(r =>
        {
            if (r.MinAge.HasValue && r.MaxAge.HasValue) return $"{r.Name}: {r.MinAge}-{r.MaxAge}";
            if (r.MinAge.HasValue) return $"{r.Name}: {r.MinAge}+";
            if (r.MaxAge.HasValue) return $"{r.Name}: -{r.MaxAge}";
            return r.Name;
        });
        return string.Join(Environment.NewLine, lines);
    }

    public static (bool Ok, List<string> Sizes, string? Error) ParseTshirtSizes(string? raw)
    {
        var source = string.IsNullOrWhiteSpace(raw)
            ? DefaultTshirtSizes
            : raw.Split([',', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var sizes = source
            .Select(s => s.Trim())
            .Where(s => s.Length > 0)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (sizes.Count == 0)
        {
            return (false, sizes, "Provide at least one T-shirt size.");
        }

        if (sizes.Any(s => s.Length > 16))
        {
            return (false, sizes, "Each T-shirt size must be 16 characters or fewer.");
        }

        return (true, sizes, null);
    }

    public static string SerializeTshirtSizes(IEnumerable<string> sizes) =>
        JsonSerializer.Serialize(sizes, JsonOptions);

    public static List<string> DeserializeTshirtSizes(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [.. DefaultTshirtSizes];
        }

        try
        {
            var list = JsonSerializer.Deserialize<List<string>>(json, JsonOptions);
            return list is { Count: > 0 } ? list : [.. DefaultTshirtSizes];
        }
        catch (JsonException)
        {
            return [.. DefaultTshirtSizes];
        }
    }
}
