namespace RegLink.Application.Services;

public static class AuditActions
{
    public const string LoginSucceeded = "ADMIN_LOGIN_OK";
    public const string LoginFailed = "ADMIN_LOGIN_FAILED";
    public const string LoginLocked = "ADMIN_LOGIN_LOCKED";
    public const string Logout = "ADMIN_LOGOUT";
    public const string PasswordChanged = "ADMIN_PASSWORD_CHANGED";
    public const string AdminSeeded = "ADMIN_SEEDED";

    public const string TournamentCreated = "TOURNAMENT_CREATED";
    public const string TournamentUpdated = "TOURNAMENT_UPDATED";
    public const string TournamentDeleted = "TOURNAMENT_DELETED";

    public const string LinkCreated = "LINK_CREATED";
    public const string LinkUpdated = "LINK_UPDATED";
    public const string LinkClosed = "LINK_CLOSED";
    public const string LinkReopened = "LINK_REOPENED";
    public const string LinkArchived = "LINK_ARCHIVED";
    public const string LinkDeleted = "LINK_DELETED";
    public const string LinkDuplicated = "LINK_DUPLICATED";

    public const string RegistrationEdited = "REGISTRATION_EDITED";
    public const string RegistrationStatusChanged = "REGISTRATION_STATUS_CHANGED";
    public const string RegistrationDeleted = "REGISTRATION_DELETED";

    public const string IdDocViewed = "ID_DOC_VIEWED";
    public const string PhotoViewed = "PHOTO_VIEWED";
    public const string ExportPdf = "EXPORT_PDF";
    public const string ExportExcel = "EXPORT_EXCEL";
    public const string DocsPurged = "DOCS_PURGED";

    public const string UserCreated = "ADMIN_USER_CREATED";
    public const string UserUpdated = "ADMIN_USER_UPDATED";
    public const string UserPasswordReset = "ADMIN_USER_PASSWORD_RESET";
    public const string UserUnlocked = "ADMIN_USER_UNLOCKED";

    public const string AuctionCreated = "AUCTION_CREATED";
    public const string AuctionUpdated = "AUCTION_UPDATED";
    public const string AuctionTeamSaved = "AUCTION_TEAM_SAVED";
    public const string AuctionTeamDeleted = "AUCTION_TEAM_DELETED";
    public const string AuctionLotSold = "AUCTION_LOT_SOLD";
    public const string AuctionLotUnsold = "AUCTION_LOT_UNSOLD";
    public const string AuctionSaleUndone = "AUCTION_SALE_UNDONE";
    public const string AuctionUnsoldRequeued = "AUCTION_UNSOLD_REQUEUED";

    public const string MatchCreated = "MATCH_CREATED";
    public const string MatchStarted = "MATCH_STARTED";
    public const string MatchCompleted = "MATCH_COMPLETED";
    public const string MatchDeleted = "MATCH_DELETED";
    public const string FixturesGenerated = "FIXTURES_GENERATED";
}

public interface IAuditService
{
    Task LogAsync(
        string action,
        string entityType,
        string? entityId,
        object? details,
        int? adminId,
        string ipHash,
        CancellationToken cancellationToken = default);
}
