namespace RegLink.Domain.Enums;

public enum IdDocMode
{
    Required = 1,
    Optional = 2,
    Off = 3
}

public static class IdDocModeValues
{
    public const string Required = "REQUIRED";
    public const string Optional = "OPTIONAL";
    public const string Off = "OFF";

    public static string ToDbValue(this IdDocMode mode) => mode switch
    {
        IdDocMode.Required => Required,
        IdDocMode.Optional => Optional,
        IdDocMode.Off => Off,
        _ => throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown ID document mode.")
    };

    public static IdDocMode Parse(string value) => value.ToUpperInvariant() switch
    {
        Required => IdDocMode.Required,
        Optional => IdDocMode.Optional,
        Off => IdDocMode.Off,
        _ => throw new ArgumentException($"Unknown ID document mode '{value}'.", nameof(value))
    };
}
