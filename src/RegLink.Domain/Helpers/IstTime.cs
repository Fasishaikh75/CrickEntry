namespace RegLink.Domain.Helpers;

/// <summary>
/// Central helper for UTC storage / IST (UTC+05:30) display and enforcement.
/// </summary>
public static class IstTime
{
    private static readonly TimeZoneInfo IstZone = ResolveIstTimeZone();

    public static TimeZoneInfo TimeZone => IstZone;

    public static DateTime UtcNow => DateTime.UtcNow;

    public static DateTime ToIst(DateTime utcDateTime)
    {
        var utc = utcDateTime.Kind == DateTimeKind.Utc
            ? utcDateTime
            : DateTime.SpecifyKind(utcDateTime, DateTimeKind.Utc);
        return TimeZoneInfo.ConvertTimeFromUtc(utc, IstZone);
    }

    public static DateTime FromIstToUtc(DateTime istLocalDateTime)
    {
        var unspecified = DateTime.SpecifyKind(istLocalDateTime, DateTimeKind.Unspecified);
        return TimeZoneInfo.ConvertTimeToUtc(unspecified, IstZone);
    }

    public static DateOnly TodayIst(DateTime? utcNow = null)
    {
        var ist = ToIst(utcNow ?? DateTime.UtcNow);
        return DateOnly.FromDateTime(ist);
    }

    public static string FormatIst(DateTime utcDateTime, string format = "dd MMM yyyy, hh:mm tt")
    {
        return $"{ToIst(utcDateTime).ToString(format, System.Globalization.CultureInfo.InvariantCulture)} IST";
    }

    private static TimeZoneInfo ResolveIstTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("India Standard Time");
        }
        catch (TimeZoneNotFoundException)
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");
        }
    }
}
