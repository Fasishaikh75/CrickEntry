using System.Globalization;
using Microsoft.EntityFrameworkCore;
using RegLink.Application.Models;
using RegLink.Application.Services;
using RegLink.Domain.Entities;
using RegLink.Domain.Helpers;
using RegLink.Infrastructure.Persistence;

namespace RegLink.Infrastructure.Services;

public sealed class TournamentService(
    RegLinkDbContext db,
    IFileStorageService fileStorage,
    IAuditService audit) : ITournamentService
{
    public async Task<IReadOnlyList<TournamentListItem>> GetAllAsync(CancellationToken cancellationToken = default)
    {
        return await db.Tournaments
            .AsNoTracking()
            .OrderByDescending(t => t.CreatedAtUtc)
            .ThenByDescending(t => t.TournamentId)
            .Select(t => new TournamentListItem(
                t.TournamentId,
                t.Name,
                t.EditionNumber,
                t.Venue,
                t.StartDate,
                t.EndDate,
                t.RegistrationLinks.Count,
                t.RegistrationLinks.SelectMany(l => l.Registrations).Count(r => !r.IsDeleted),
                t.CreatedAtUtc,
                t.LogoPath != null))
            .ToListAsync(cancellationToken);
    }

    public Task<Tournament?> GetByIdAsync(int id, CancellationToken cancellationToken = default)
    {
        return db.Tournaments.AsNoTracking().FirstOrDefaultAsync(t => t.TournamentId == id, cancellationToken);
    }

    public async Task<(OperationResult Result, int? TournamentId)> CreateAsync(
        TournamentInput input,
        UploadFilePayload? logo,
        int adminId,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        var error = Validate(input);
        if (error is not null)
        {
            return (OperationResult.Fail(error), null);
        }

        string? logoPath = null;
        if (logo is not null)
        {
            var saved = await fileStorage.SaveAsync(logo, UploadCategory.Banner, cancellationToken);
            if (!saved.Succeeded)
            {
                return (OperationResult.Fail(saved.ErrorMessage ?? "Invalid tournament logo image."), null);
            }
            logoPath = saved.RelativePath;
        }

        try
        {
            var tournament = new Tournament
            {
                Name = input.Name.Trim(),
                EditionNumber = input.EditionNumber,
                Venue = input.Venue.Trim(),
                StartDate = input.StartDate,
                EndDate = input.EndDate,
                LogoPath = logoPath,
                CreatedAtUtc = IstTime.UtcNow
            };

            db.Tournaments.Add(tournament);
            await db.SaveChangesAsync(cancellationToken);

            await audit.LogAsync(
                AuditActions.TournamentCreated,
                "Tournament",
                tournament.TournamentId.ToString(CultureInfo.InvariantCulture),
                new { tournament.Name, tournament.EditionNumber, hasLogo = logoPath is not null },
                adminId,
                ipHash,
                cancellationToken);

            return (OperationResult.Ok(), tournament.TournamentId);
        }
        catch
        {
            fileStorage.TryDelete(logoPath, UploadCategory.Banner);
            throw;
        }
    }

    public async Task<OperationResult> UpdateAsync(
        int id,
        TournamentInput input,
        UploadFilePayload? logo,
        int adminId,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        var error = Validate(input);
        if (error is not null)
        {
            return OperationResult.Fail(error);
        }

        var tournament = await db.Tournaments.FirstOrDefaultAsync(t => t.TournamentId == id, cancellationToken);
        if (tournament is null)
        {
            return OperationResult.Fail("Tournament not found.");
        }

        string? newLogoPath = null;
        string? oldLogoToDelete = null;

        if (logo is not null)
        {
            var saved = await fileStorage.SaveAsync(logo, UploadCategory.Banner, cancellationToken);
            if (!saved.Succeeded)
            {
                return OperationResult.Fail(saved.ErrorMessage ?? "Invalid tournament logo image.");
            }
            newLogoPath = saved.RelativePath;
            oldLogoToDelete = tournament.LogoPath;
        }
        else if (input.RemoveLogo && tournament.LogoPath is not null)
        {
            oldLogoToDelete = tournament.LogoPath;
        }

        try
        {
            tournament.Name = input.Name.Trim();
            tournament.EditionNumber = input.EditionNumber;
            tournament.Venue = input.Venue.Trim();
            tournament.StartDate = input.StartDate;
            tournament.EndDate = input.EndDate;

            if (newLogoPath is not null)
            {
                tournament.LogoPath = newLogoPath;
            }
            else if (input.RemoveLogo)
            {
                tournament.LogoPath = null;
            }

            await db.SaveChangesAsync(cancellationToken);

            if (oldLogoToDelete is not null)
            {
                fileStorage.TryDelete(oldLogoToDelete, UploadCategory.Banner);
            }

            await audit.LogAsync(
                AuditActions.TournamentUpdated,
                "Tournament",
                tournament.TournamentId.ToString(CultureInfo.InvariantCulture),
                new { tournament.Name, tournament.EditionNumber },
                adminId,
                ipHash,
                cancellationToken);

            return OperationResult.Ok();
        }
        catch
        {
            fileStorage.TryDelete(newLogoPath, UploadCategory.Banner);
            throw;
        }
    }

    public async Task<OperationResult> DeleteAsync(
        int id,
        int adminId,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        var tournament = await db.Tournaments
            .Include(t => t.RegistrationLinks)
            .FirstOrDefaultAsync(t => t.TournamentId == id, cancellationToken);

        if (tournament is null)
        {
            return OperationResult.Fail("Tournament not found.");
        }

        var hasRegistrations = await db.Registrations
            .AnyAsync(r => r.Link.TournamentId == id, cancellationToken);
        if (hasRegistrations)
        {
            return OperationResult.Fail("Cannot delete this tournament because registrations exist.");
        }

        if (tournament.RegistrationLinks.Count > 0)
        {
            return OperationResult.Fail("Cannot delete this tournament while registration links exist. Delete or reassign the links first.");
        }

        var logoPath = tournament.LogoPath;
        db.Tournaments.Remove(tournament);
        await db.SaveChangesAsync(cancellationToken);
        fileStorage.TryDelete(logoPath, UploadCategory.Banner);

        await audit.LogAsync(
            AuditActions.TournamentDeleted,
            "Tournament",
            id.ToString(CultureInfo.InvariantCulture),
            new { tournament.Name },
            adminId,
            ipHash,
            cancellationToken);

        return OperationResult.Ok();
    }

    private static string? Validate(TournamentInput input)
    {
        var name = (input.Name ?? string.Empty).Trim();
        var venue = (input.Venue ?? string.Empty).Trim();

        if (name.Length < 2 || name.Length > 150)
        {
            return "Tournament name must be between 2 and 150 characters.";
        }

        if (input.EditionNumber < 1 || input.EditionNumber > 100)
        {
            return "Edition number must be between 1 and 100.";
        }

        if (venue.Length < 2 || venue.Length > 200)
        {
            return "Venue must be between 2 and 200 characters.";
        }

        if (input.StartDate.HasValue && input.EndDate.HasValue && input.EndDate.Value < input.StartDate.Value)
        {
            return "End date cannot be earlier than start date.";
        }

        return null;
    }
}
