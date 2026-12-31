using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using RegLink.Application.Services;

namespace RegLink.Web.Security;

/// <summary>
/// Stateless Data Protection tokens for:
///  1. Form-load timestamp (expiry grace window + minimum fill-time bot check)
///  2. One-time success page display (prevents enumeration of other registrations)
/// </summary>
public sealed class FormTokenService(IDataProtectionProvider dataProtectionProvider) : IFormTokenService
{
    private readonly ITimeLimitedDataProtector _timingProtector = dataProtectionProvider
        .CreateProtector("RegLink.FormTiming.v1")
        .ToTimeLimitedDataProtector();

    private readonly ITimeLimitedDataProtector _successProtector = dataProtectionProvider
        .CreateProtector("RegLink.RegistrationSuccess.v1")
        .ToTimeLimitedDataProtector();

    public string ProtectFormTiming(int linkId, DateTime loadedAtUtc)
    {
        var json = JsonSerializer.Serialize(new FormTimingToken(linkId, loadedAtUtc));
        return _timingProtector.Protect(json, TimeSpan.FromHours(6));
    }

    public FormTimingToken? UnprotectFormTiming(string? token, int expectedLinkId)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        try
        {
            var json = _timingProtector.Unprotect(token);
            var payload = JsonSerializer.Deserialize<FormTimingToken>(json);
            return payload is not null && payload.LinkId == expectedLinkId ? payload : null;
        }
        catch
        {
            return null;
        }
    }

    public string ProtectSuccessToken(RegistrationSuccessToken payload)
    {
        var json = JsonSerializer.Serialize(payload);
        return _successProtector.Protect(json, TimeSpan.FromMinutes(30));
    }

    public RegistrationSuccessToken? UnprotectSuccessToken(string? token, int expectedLinkId)
    {
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        try
        {
            var json = _successProtector.Unprotect(token);
            var payload = JsonSerializer.Deserialize<RegistrationSuccessToken>(json);
            return payload is not null && payload.LinkId == expectedLinkId ? payload : null;
        }
        catch
        {
            return null;
        }
    }
}
