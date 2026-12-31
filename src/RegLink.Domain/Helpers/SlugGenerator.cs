using System.Security.Cryptography;

namespace RegLink.Domain.Helpers;

/// <summary>
/// Generates cryptographically random, URL-safe slugs (default 10 chars).
/// </summary>
public static class SlugGenerator
{
    private const string Alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789";

    public static string Generate(int length = 10)
    {
        if (length <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(length), "Slug length must be positive.");
        }

        return RandomNumberGenerator.GetString(Alphabet, length);
    }
}
