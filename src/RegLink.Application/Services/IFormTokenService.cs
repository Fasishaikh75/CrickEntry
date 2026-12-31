namespace RegLink.Application.Services;

public sealed record FormTimingToken(int LinkId, DateTime LoadedAtUtc);
public sealed record RegistrationSuccessToken(int LinkId, int RegNumber, DateTime SubmittedAtUtc, string TournamentName, string LinkTitle);

public interface IFormTokenService
{
    string ProtectFormTiming(int linkId, DateTime loadedAtUtc);
    FormTimingToken? UnprotectFormTiming(string? token, int expectedLinkId);

    string ProtectSuccessToken(RegistrationSuccessToken payload);
    RegistrationSuccessToken? UnprotectSuccessToken(string? token, int expectedLinkId);
}
