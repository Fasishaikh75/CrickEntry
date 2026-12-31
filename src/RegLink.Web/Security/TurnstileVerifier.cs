using System.Text.Json;
using Microsoft.Extensions.Options;
using RegLink.Application.Common;
using RegLink.Application.Services;

namespace RegLink.Web.Security;

/// <summary>
/// Optional Cloudflare Turnstile CAPTCHA hook. Disabled by default (Turnstile:Enabled = false).
/// </summary>
public sealed class TurnstileVerifier(
    IHttpClientFactory httpClientFactory,
    IOptions<TurnstileOptions> options,
    ILogger<TurnstileVerifier> logger) : ITurnstileVerifier
{
    private readonly TurnstileOptions _options = options.Value;

    public bool IsEnabled => _options.Enabled &&
                             !string.IsNullOrWhiteSpace(_options.SiteKey) &&
                             !string.IsNullOrWhiteSpace(_options.SecretKey);

    public string SiteKey => _options.SiteKey;

    public async Task<bool> VerifyAsync(string? token, string? remoteIp, CancellationToken cancellationToken = default)
    {
        if (!IsEnabled)
        {
            return true;
        }

        if (string.IsNullOrWhiteSpace(token))
        {
            return false;
        }

        try
        {
            var client = httpClientFactory.CreateClient("Turnstile");
            using var content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["secret"] = _options.SecretKey,
                ["response"] = token,
                ["remoteip"] = remoteIp ?? string.Empty
            });

            using var response = await client.PostAsync("https://challenges.cloudflare.com/turnstile/v0/siteverify", content, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                return false;
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            return doc.RootElement.TryGetProperty("success", out var successProp) && successProp.GetBoolean();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Turnstile verification call failed.");
            return false;
        }
    }
}
