using RegLink.Application.Models;

namespace RegLink.Application.Services;

public interface IScoringService
{
    Task<IReadOnlyList<MatchListItem>> GetAllMatchesAsync(int? tournamentId = null, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<ScoringTeamPickerItem>> GetAvailableTeamsAsync(CancellationToken cancellationToken = default);
    Task<(OperationResult Result, int? MatchId)> CreateMatchAsync(CreateMatchInput input, int adminId, string ipHash, CancellationToken cancellationToken = default);
    Task<(OperationResult Result, int CreatedCount, int SkippedCount)> GenerateFixturesAsync(GenerateFixturesInput input, int adminId, string ipHash, CancellationToken cancellationToken = default);
    Task<OperationResult> DeleteScheduledMatchAsync(int matchId, int adminId, string ipHash, CancellationToken cancellationToken = default);
    Task<ScoringActionResult> StartMatchAsync(int matchId, StartMatchInput input, int adminId, string ipHash, CancellationToken cancellationToken = default);
    Task<ScoringActionResult> SetCreasePlayersAsync(int matchId, SetCreaseInput input, CancellationToken cancellationToken = default);
    Task<ScoringActionResult> RecordBallAsync(int matchId, RecordBallInput input, int adminId, string ipHash, CancellationToken cancellationToken = default);
    Task<ScoringActionResult> UndoLastBallAsync(int matchId, CancellationToken cancellationToken = default);
    Task<ScoringActionResult> EndInningsEarlyAsync(int matchId, int adminId, string ipHash, CancellationToken cancellationToken = default);
    Task<LiveMatchState?> GetLiveStateByIdAsync(int matchId, CancellationToken cancellationToken = default);
    Task<LiveMatchState?> GetLiveStateByCodeAsync(string publicCode, CancellationToken cancellationToken = default);
    Task<TournamentStandingsViewModel?> GetStandingsAsync(int tournamentId, CancellationToken cancellationToken = default);
}
