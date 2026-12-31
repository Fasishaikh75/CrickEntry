using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RegLink.Application.Common;
using RegLink.Application.Models;
using RegLink.Application.Services;
using RegLink.Domain.Entities;
using RegLink.Domain.Helpers;
using RegLink.Infrastructure.Persistence;

namespace RegLink.Infrastructure.Services;

public sealed class LinkService(
    RegLinkDbContext db,
    IFileStorageService fileStorage,
    IAuditService audit,
    IOptions<RegistrationOptions> regOptions) : ILinkService
{
    private readonly RegistrationOptions _regOptions = regOptions.Value;

    public async Task<IReadOnlyList<LinkListItem>> GetListAsync(
        bool includeArchived,
        string requestBaseUrl,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = IstTime.UtcNow;

        var query = db.RegistrationLinks
            .AsNoTracking()
            .Include(l => l.Tournament)
            .AsQueryable();

        if (!includeArchived)
        {
            query = query.Where(l => !l.IsArchived);
        }

        var rows = await query
            .OrderByDescending(l => l.CreatedAtUtc)
            .ThenByDescending(l => l.LinkId)
            .Select(l => new
            {
                l.LinkId,
                l.TournamentId,
                TournamentName = l.Tournament.Name,
                l.Tournament.EditionNumber,
                l.Slug,
                l.Title,
                l.OpensAtUtc,
                l.ExpiresAtUtc,
                l.IsOpen,
                l.IsArchived,
                l.MaxRegistrations,
                ActiveCount = l.Registrations.Count(r => !r.IsDeleted),
                HasBanner = l.BannerPath != null || l.Tournament.LogoPath != null
            })
            .ToListAsync(cancellationToken);

        return rows.Select(r =>
        {
            var status = LinkStatusCalculator.ComputeStatus(
                r.IsOpen, r.OpensAtUtc, r.ExpiresAtUtc, r.MaxRegistrations, r.ActiveCount, nowUtc);
            var publicUrl = BuildPublicUrl(r.Slug, requestBaseUrl);
            return new LinkListItem(
                r.LinkId,
                r.TournamentId,
                r.TournamentName,
                r.EditionNumber,
                r.Slug,
                r.Title,
                r.OpensAtUtc,
                r.ExpiresAtUtc,
                r.IsOpen,
                r.IsArchived,
                r.MaxRegistrations,
                r.ActiveCount,
                status,
                LinkStatusCalculator.FormatTimeLeft(status, r.OpensAtUtc, r.ExpiresAtUtc, nowUtc),
                publicUrl,
                BuildWhatsAppShareUrl(r.Title, r.ExpiresAtUtc, publicUrl),
                r.HasBanner);
        }).ToList();
    }

    public Task<RegistrationLink?> GetByIdAsync(int linkId, CancellationToken cancellationToken = default)
    {
        return db.RegistrationLinks
            .AsNoTracking()
            .Include(l => l.Tournament)
            .FirstOrDefaultAsync(l => l.LinkId == linkId, cancellationToken);
    }

    public Task<RegistrationLink?> GetBySlugAsync(string slug, CancellationToken cancellationToken = default)
    {
        return db.RegistrationLinks
            .AsNoTracking()
            .Include(l => l.Tournament)
            .FirstOrDefaultAsync(l => l.Slug == slug, cancellationToken);
    }

    public async Task<(OperationResult Result, int? LinkId)> CreateAsync(
        LinkInput input,
        UploadFilePayload? banner,
        int adminId,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        var (ok, categories, sizes, error) = await ValidateInputAsync(input, cancellationToken);
        if (!ok)
        {
            return (OperationResult.Fail(error!), null);
        }

        string? bannerPath = null;
        if (banner is not null)
        {
            var saved = await fileStorage.SaveAsync(banner, UploadCategory.Banner, cancellationToken);
            if (!saved.Succeeded)
            {
                return (OperationResult.Fail(saved.ErrorMessage ?? "Invalid banner image."), null);
            }
            bannerPath = saved.RelativePath;
        }

        try
        {
            var now = IstTime.UtcNow;
            var slug = await GenerateUniqueSlugAsync(cancellationToken);

            var link = new RegistrationLink
            {
                TournamentId = input.TournamentId,
                Slug = slug,
                Title = input.Title.Trim(),
                Details = (input.Details ?? string.Empty).Trim(),
                BannerPath = bannerPath,
                OpensAtUtc = input.OpensAtIst.HasValue ? IstTime.FromIstToUtc(input.OpensAtIst.Value) : null,
                ExpiresAtUtc = IstTime.FromIstToUtc(input.ExpiresAtIst),
                IsOpen = input.IsOpen,
                MaxRegistrations = input.MaxRegistrations,
                AgeCategoriesJson = LinkStatusCalculator.SerializeAgeCategories(categories),
                AgeOnDate = input.AgeOnDate,
                TshirtSizesJson = LinkStatusCalculator.SerializeTshirtSizes(sizes),
                IdDocMode = input.IdDocMode,
                IdDocLabel = string.IsNullOrWhiteSpace(input.IdDocLabel) ? "Aadhaar card" : input.IdDocLabel.Trim(),
                NextRegNumber = 1,
                IsArchived = false,
                PurgeDocsAfterDays = input.PurgeDocsAfterDays,
                CreatedBy = adminId,
                CreatedAtUtc = now,
                UpdatedAtUtc = now
            };

            db.RegistrationLinks.Add(link);
            await db.SaveChangesAsync(cancellationToken);

            await audit.LogAsync(
                AuditActions.LinkCreated,
                "RegistrationLink",
                link.LinkId.ToString(CultureInfo.InvariantCulture),
                new { link.Title, link.Slug, link.TournamentId },
                adminId,
                ipHash,
                cancellationToken);

            return (OperationResult.Ok(), link.LinkId);
        }
        catch
        {
            fileStorage.TryDelete(bannerPath, UploadCategory.Banner);
            throw;
        }
    }

    public async Task<OperationResult> UpdateAsync(
        int linkId,
        LinkInput input,
        UploadFilePayload? banner,
        int adminId,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        var (ok, categories, sizes, error) = await ValidateInputAsync(input, cancellationToken);
        if (!ok)
        {
            return OperationResult.Fail(error!);
        }

        var link = await db.RegistrationLinks.FirstOrDefaultAsync(l => l.LinkId == linkId, cancellationToken);
        if (link is null)
        {
            return OperationResult.Fail("Registration link not found.");
        }

        string? newBannerPath = null;
        string? oldBannerToDelete = null;

        if (banner is not null)
        {
            var saved = await fileStorage.SaveAsync(banner, UploadCategory.Banner, cancellationToken);
            if (!saved.Succeeded)
            {
                return OperationResult.Fail(saved.ErrorMessage ?? "Invalid banner image.");
            }
            newBannerPath = saved.RelativePath;
            oldBannerToDelete = link.BannerPath;
        }
        else if (input.RemoveBanner && link.BannerPath is not null)
        {
            oldBannerToDelete = link.BannerPath;
        }

        try
        {
            link.TournamentId = input.TournamentId;
            link.Title = input.Title.Trim();
            link.Details = (input.Details ?? string.Empty).Trim();
            link.OpensAtUtc = input.OpensAtIst.HasValue ? IstTime.FromIstToUtc(input.OpensAtIst.Value) : null;
            link.ExpiresAtUtc = IstTime.FromIstToUtc(input.ExpiresAtIst);
            link.IsOpen = input.IsOpen;
            link.MaxRegistrations = input.MaxRegistrations;
            link.AgeCategoriesJson = LinkStatusCalculator.SerializeAgeCategories(categories);
            link.AgeOnDate = input.AgeOnDate;
            link.TshirtSizesJson = LinkStatusCalculator.SerializeTshirtSizes(sizes);
            link.IdDocMode = input.IdDocMode;
            link.IdDocLabel = string.IsNullOrWhiteSpace(input.IdDocLabel) ? "Aadhaar card" : input.IdDocLabel.Trim();
            link.PurgeDocsAfterDays = input.PurgeDocsAfterDays;
            link.UpdatedAtUtc = IstTime.UtcNow;

            if (newBannerPath is not null)
            {
                link.BannerPath = newBannerPath;
            }
            else if (input.RemoveBanner)
            {
                link.BannerPath = null;
            }

            await db.SaveChangesAsync(cancellationToken);

            if (oldBannerToDelete is not null)
            {
                fileStorage.TryDelete(oldBannerToDelete, UploadCategory.Banner);
            }

            await audit.LogAsync(
                AuditActions.LinkUpdated,
                "RegistrationLink",
                link.LinkId.ToString(CultureInfo.InvariantCulture),
                new { link.Title, link.ExpiresAtUtc, link.IsOpen },
                adminId,
                ipHash,
                cancellationToken);

            return OperationResult.Ok();
        }
        catch
        {
            fileStorage.TryDelete(newBannerPath, UploadCategory.Banner);
            throw;
        }
    }

    public async Task<OperationResult> ExtendExpiryAsync(
        int linkId,
        DateTime newExpiresAtIst,
        int adminId,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        var link = await db.RegistrationLinks.FirstOrDefaultAsync(l => l.LinkId == linkId, cancellationToken);
        if (link is null)
        {
            return OperationResult.Fail("Registration link not found.");
        }

        var newExpiryUtc = IstTime.FromIstToUtc(newExpiresAtIst);
        if (link.OpensAtUtc.HasValue && newExpiryUtc <= link.OpensAtUtc.Value)
        {
            return OperationResult.Fail("Expiry date/time must be after the opens-at date/time.");
        }

        link.ExpiresAtUtc = newExpiryUtc;
        link.UpdatedAtUtc = IstTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        await audit.LogAsync(
            AuditActions.LinkUpdated,
            "RegistrationLink",
            link.LinkId.ToString(CultureInfo.InvariantCulture),
            new { action = "extend_expiry", expiresAtUtc = newExpiryUtc },
            adminId,
            ipHash,
            cancellationToken);

        return OperationResult.Ok();
    }

    public async Task<OperationResult> SetOpenStateAsync(
        int linkId,
        bool isOpen,
        int adminId,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        var link = await db.RegistrationLinks.FirstOrDefaultAsync(l => l.LinkId == linkId, cancellationToken);
        if (link is null)
        {
            return OperationResult.Fail("Registration link not found.");
        }

        link.IsOpen = isOpen;
        link.UpdatedAtUtc = IstTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        await audit.LogAsync(
            isOpen ? AuditActions.LinkReopened : AuditActions.LinkClosed,
            "RegistrationLink",
            link.LinkId.ToString(CultureInfo.InvariantCulture),
            new { link.Title },
            adminId,
            ipHash,
            cancellationToken);

        return OperationResult.Ok();
    }

    public async Task<(OperationResult Result, int? NewLinkId)> DuplicateAsync(
        int linkId,
        int adminId,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        var source = await db.RegistrationLinks.AsNoTracking().FirstOrDefaultAsync(l => l.LinkId == linkId, cancellationToken);
        if (source is null)
        {
            return (OperationResult.Fail("Registration link not found."), null);
        }

        var now = IstTime.UtcNow;
        var slug = await GenerateUniqueSlugAsync(cancellationToken);

        var copyTitle = source.Title.Length <= 143 ? $"{source.Title} (Copy)" : source.Title;
        var copy = new RegistrationLink
        {
            TournamentId = source.TournamentId,
            Slug = slug,
            Title = copyTitle,
            Details = source.Details,
            BannerPath = null, // Do not share file ownership across links.
            OpensAtUtc = source.OpensAtUtc,
            ExpiresAtUtc = source.ExpiresAtUtc > now ? source.ExpiresAtUtc : now.AddDays(7),
            IsOpen = false, // Start closed so admin can review before sharing.
            MaxRegistrations = source.MaxRegistrations,
            AgeCategoriesJson = source.AgeCategoriesJson,
            AgeOnDate = source.AgeOnDate,
            TshirtSizesJson = source.TshirtSizesJson,
            IdDocMode = source.IdDocMode,
            IdDocLabel = source.IdDocLabel,
            NextRegNumber = 1,
            IsArchived = false,
            PurgeDocsAfterDays = source.PurgeDocsAfterDays,
            CreatedBy = adminId,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        db.RegistrationLinks.Add(copy);
        await db.SaveChangesAsync(cancellationToken);

        await audit.LogAsync(
            AuditActions.LinkDuplicated,
            "RegistrationLink",
            copy.LinkId.ToString(CultureInfo.InvariantCulture),
            new { sourceLinkId = source.LinkId, copy.Slug },
            adminId,
            ipHash,
            cancellationToken);

        return (OperationResult.Ok(), copy.LinkId);
    }

    public async Task<OperationResult> ArchiveAsync(
        int linkId,
        bool archive,
        int adminId,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        var link = await db.RegistrationLinks.FirstOrDefaultAsync(l => l.LinkId == linkId, cancellationToken);
        if (link is null)
        {
            return OperationResult.Fail("Registration link not found.");
        }

        link.IsArchived = archive;
        if (archive)
        {
            link.IsOpen = false;
        }
        link.UpdatedAtUtc = IstTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        await audit.LogAsync(
            AuditActions.LinkArchived,
            "RegistrationLink",
            link.LinkId.ToString(CultureInfo.InvariantCulture),
            new { archived = archive },
            adminId,
            ipHash,
            cancellationToken);

        return OperationResult.Ok();
    }

    public async Task<OperationResult> DeleteAsync(
        int linkId,
        int adminId,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        var link = await db.RegistrationLinks.FirstOrDefaultAsync(l => l.LinkId == linkId, cancellationToken);
        if (link is null)
        {
            return OperationResult.Fail("Registration link not found.");
        }

        var hasRegs = await db.Registrations.AnyAsync(r => r.LinkId == linkId, cancellationToken);
        if (hasRegs)
        {
            return OperationResult.Fail("Cannot delete a link that has registrations. Archive it instead.");
        }

        var bannerPath = link.BannerPath;
        db.RegistrationLinks.Remove(link);
        await db.SaveChangesAsync(cancellationToken);
        fileStorage.TryDelete(bannerPath, UploadCategory.Banner);

        await audit.LogAsync(
            AuditActions.LinkDeleted,
            "RegistrationLink",
            linkId.ToString(CultureInfo.InvariantCulture),
            new { link.Title, link.Slug },
            adminId,
            ipHash,
            cancellationToken);

        return OperationResult.Ok();
    }

    public string BuildPublicUrl(string slug, string requestBaseUrl)
    {
        var baseUrl = string.IsNullOrWhiteSpace(_regOptions.BaseUrl)
            ? requestBaseUrl
            : _regOptions.BaseUrl;
        return $"{baseUrl.TrimEnd('/')}/r/{slug}";
    }

    public string BuildWhatsAppShareUrl(string title, DateTime expiresAtUtc, string publicUrl)
    {
        var message = $"🏏 *{title}*\nRegister online on CricEntry before {IstTime.FormatIst(expiresAtUtc)}:\n{publicUrl}";
        return $"https://wa.me/?text={Uri.EscapeDataString(message)}";
    }

    private async Task<(bool Ok, List<AgeCategoryRule> Categories, List<string> Sizes, string? Error)> ValidateInputAsync(
        LinkInput input,
        CancellationToken cancellationToken)
    {
        var tournamentExists = await db.Tournaments.AnyAsync(t => t.TournamentId == input.TournamentId, cancellationToken);
        if (!tournamentExists)
        {
            return (false, [], [], "Please select a valid tournament.");
        }

        var title = (input.Title ?? string.Empty).Trim();
        if (title.Length < 3 || title.Length > 150)
        {
            return (false, [], [], "Link title must be between 3 and 150 characters.");
        }

        if (input.ExpiresAtIst == default)
        {
            return (false, [], [], "Expiry date and time are required.");
        }

        if (input.OpensAtIst.HasValue && input.ExpiresAtIst <= input.OpensAtIst.Value)
        {
            return (false, [], [], "Expiry date/time must be after the opens-at date/time.");
        }

        if (input.MaxRegistrations.HasValue && input.MaxRegistrations.Value <= 0)
        {
            return (false, [], [], "Max registrations must be a positive number.");
        }

        if (input.PurgeDocsAfterDays.HasValue && input.PurgeDocsAfterDays.Value < 1)
        {
            return (false, [], [], "Auto-purge days must be at least 1.");
        }

        if ((input.IdDocLabel ?? string.Empty).Trim().Length > 80)
        {
            return (false, [], [], "ID document label must be 80 characters or fewer.");
        }

        var (catOk, categories, catErr) = LinkStatusCalculator.ParseAgeCategories(input.AgeCategoriesRaw);
        if (!catOk)
        {
            return (false, [], [], catErr);
        }

        var (sizeOk, sizes, sizeErr) = LinkStatusCalculator.ParseTshirtSizes(input.TshirtSizesRaw);
        if (!sizeOk)
        {
            return (false, [], [], sizeErr);
        }

        return (true, categories, sizes, null);
    }

    private async Task<string> GenerateUniqueSlugAsync(CancellationToken cancellationToken)
    {
        for (var attempt = 0; attempt < 10; attempt++)
        {
            var candidate = SlugGenerator.Generate(10);
            var exists = await db.RegistrationLinks.AnyAsync(l => l.Slug == candidate, cancellationToken);
            if (!exists)
            {
                return candidate;
            }
        }

        throw new InvalidOperationException("Failed to generate a unique registration slug.");
    }
}
