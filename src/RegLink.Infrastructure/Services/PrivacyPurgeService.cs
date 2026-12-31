using System.Globalization;
using Microsoft.EntityFrameworkCore;
using RegLink.Application.Models;
using RegLink.Application.Services;
using RegLink.Domain.Helpers;
using RegLink.Infrastructure.Persistence;

namespace RegLink.Infrastructure.Services;

public sealed class PrivacyPurgeService(
    RegLinkDbContext db,
    IFileStorageService fileStorage,
    IAuditService audit) : IPrivacyPurgeService
{
    public async Task<(OperationResult Result, int PurgedCount)> PurgeLinkIdDocsAsync(
        int linkId,
        int? actorAdminId,
        string ipHash,
        string reason,
        CancellationToken cancellationToken = default)
    {
        var link = await db.RegistrationLinks.FirstOrDefaultAsync(l => l.LinkId == linkId, cancellationToken);
        if (link is null)
        {
            return (OperationResult.Fail("Registration link not found."), 0);
        }

        var regs = await db.Registrations
            .Where(r => r.LinkId == linkId && r.IdDocPath != null)
            .ToListAsync(cancellationToken);

        var count = 0;
        foreach (var reg in regs)
        {
            var path = reg.IdDocPath;
            reg.IdDocPath = null;
            fileStorage.TryDelete(path, UploadCategory.IdDocument);
            count++;
        }

        link.DocsPurgedAtUtc = IstTime.UtcNow;
        link.UpdatedAtUtc = IstTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);

        await audit.LogAsync(
            AuditActions.DocsPurged,
            "RegistrationLink",
            linkId.ToString(CultureInfo.InvariantCulture),
            new { purgedFiles = count, reason },
            actorAdminId,
            ipHash,
            cancellationToken);

        return (OperationResult.Ok(), count);
    }

    public async Task<int> RunLazyAutoPurgeAsync(string ipHash, CancellationToken cancellationToken = default)
    {
        var nowUtc = IstTime.UtcNow;

        // Fetch only links configured for auto-purge that haven't been purged yet and are past expiry.
        var candidates = await db.RegistrationLinks
            .AsNoTracking()
            .Where(l => l.PurgeDocsAfterDays != null && l.DocsPurgedAtUtc == null && l.ExpiresAtUtc < nowUtc)
            .Select(l => new { l.LinkId, l.ExpiresAtUtc, PurgeDays = l.PurgeDocsAfterDays!.Value })
            .ToListAsync(cancellationToken);

        var totalPurged = 0;
        foreach (var c in candidates)
        {
            if (nowUtc >= c.ExpiresAtUtc.AddDays(c.PurgeDays))
            {
                var (_, purged) = await PurgeLinkIdDocsAsync(
                    c.LinkId,
                    null,
                    ipHash,
                    $"auto_purge_{c.PurgeDays}_days",
                    cancellationToken);
                totalPurged += purged;
            }
        }

        return totalPurged;
    }
}
