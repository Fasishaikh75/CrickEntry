using RegLink.Application.Models;
using RegLink.Domain.Enums;

namespace RegLink.Application.Services;

public interface IAuctionService
{
    Task<IReadOnlyList<AuctionListItem>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<int?> GetAuctionIdByTournamentAsync(int tournamentId, CancellationToken cancellationToken = default);
    Task<(OperationResult Result, int? AuctionId)> CreateOrOpenForTournamentAsync(CreateAuctionInput input, int adminId, string ipHash, CancellationToken cancellationToken = default);
    Task<AuctionSetupViewModel?> GetSetupAsync(int auctionId, CancellationToken cancellationToken = default);
    Task<OperationResult> UpdateSettingsAsync(int auctionId, AuctionSettingsInput input, int adminId, string ipHash, CancellationToken cancellationToken = default);
    Task<(OperationResult Result, int AddedCount)> SyncPlayersIntoBowlAsync(int auctionId, bool approvedOnly, int adminId, string ipHash, CancellationToken cancellationToken = default);
    Task<OperationResult> SaveTeamAsync(int auctionId, AuctionTeamInput input, int adminId, string ipHash, CancellationToken cancellationToken = default);
    Task<OperationResult> DeleteTeamAsync(int auctionId, int teamId, int adminId, string ipHash, CancellationToken cancellationToken = default);
    Task<OperationResult> SetStatusAsync(int auctionId, AuctionStatus status, int adminId, string ipHash, CancellationToken cancellationToken = default);
    Task<AuctionLiveState?> GetLiveStateAsync(int auctionId, CancellationToken cancellationToken = default);
    Task<AuctionActionResult> PickRandomChitAsync(int auctionId, int adminId, string ipHash, CancellationToken cancellationToken = default);
    Task<AuctionActionResult> MarkSoldAsync(int auctionId, long lotId, int teamId, int price, int adminId, string ipHash, CancellationToken cancellationToken = default);
    Task<AuctionActionResult> MarkUnsoldAsync(int auctionId, long lotId, int adminId, string ipHash, CancellationToken cancellationToken = default);
    Task<AuctionActionResult> UndoLastSaleAsync(int auctionId, int adminId, string ipHash, CancellationToken cancellationToken = default);
    Task<AuctionActionResult> PutUnsoldBackInBowlAsync(int auctionId, int adminId, string ipHash, CancellationToken cancellationToken = default);
    Task<AuctionResultsViewModel?> GetResultsAsync(int auctionId, string? search = null, string? role = null, CancellationToken cancellationToken = default);
    Task<ExportFileResult> ExportResultsExcelAsync(int auctionId, int adminId, string ipHash, CancellationToken cancellationToken = default);
}
