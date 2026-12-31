using Microsoft.EntityFrameworkCore;
using RegLink.Application.Models;
using RegLink.Application.Services;
using RegLink.Domain.Enums;
using RegLink.Domain.Helpers;
using RegLink.Infrastructure.Persistence;

namespace RegLink.Infrastructure.Services;

public sealed class DashboardService(RegLinkDbContext db) : IDashboardService
{
    public async Task<DashboardViewModel> GetDashboardAsync(
        string requestBaseUrl,
        CancellationToken cancellationToken = default)
    {
        var nowUtc = IstTime.UtcNow;

        var tournamentCount = await db.Tournaments.CountAsync(cancellationToken);
        var activeStaffCount = await db.AdminUsers.CountAsync(u => u.IsActive && u.Role == UserRole.Staff, cancellationToken);

        var links = await db.RegistrationLinks
            .AsNoTracking()
            .Include(l => l.Tournament)
            .Where(l => !l.IsArchived)
            .Select(l => new
            {
                l.LinkId,
                l.Title,
                TournamentName = l.Tournament.Name,
                l.Slug,
                l.IsOpen,
                l.OpensAtUtc,
                l.ExpiresAtUtc,
                l.MaxRegistrations,
                l.DocsPurgedAtUtc,
                ActiveCount = l.Registrations.Count(r => !r.IsDeleted)
            })
            .ToListAsync(cancellationToken);

        var linkSummaries = links.Select(l =>
        {
            var status = LinkStatusCalculator.ComputeStatus(
                l.IsOpen, l.OpensAtUtc, l.ExpiresAtUtc, l.MaxRegistrations, l.ActiveCount, nowUtc);
            return new DashboardLinkSummary(
                l.LinkId,
                l.Title,
                l.TournamentName,
                l.Slug,
                status,
                l.ActiveCount,
                l.MaxRegistrations,
                l.ExpiresAtUtc,
                LinkStatusCalculator.FormatTimeLeft(status, l.OpensAtUtc, l.ExpiresAtUtc, nowUtc));
        }).ToList();

        var openLinkCount = linkSummaries.Count(l => l.Status == LinkStatus.Open);
        var purgedLinksNotice = links.Count(l => l.DocsPurgedAtUtc.HasValue);

        var regBase = db.Registrations.AsNoTracking().Where(r => !r.IsDeleted);

        var statusCounts = await regBase
            .GroupBy(r => r.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var pending = statusCounts.FirstOrDefault(s => s.Status == RegistrationStatus.Pending)?.Count ?? 0;
        var approved = statusCounts.FirstOrDefault(s => s.Status == RegistrationStatus.Approved)?.Count ?? 0;
        var rejected = statusCounts.FirstOrDefault(s => s.Status == RegistrationStatus.Rejected)?.Count ?? 0;
        var total = pending + approved + rejected;

        var roleCounts = await regBase
            .GroupBy(r => r.PlayerRole)
            .Select(g => new { Role = g.Key, Count = g.Count() })
            .OrderByDescending(x => x.Count)
            .ToListAsync(cancellationToken);

        var dupJerseyCount = await regBase
            .Where(r => r.Status != RegistrationStatus.Rejected)
            .GroupBy(r => new { r.LinkId, r.TshirtNumber })
            .Where(g => g.Count() > 1)
            .CountAsync(cancellationToken);

        var roleBars = roleCounts
            .Select(r => new DashboardBarItem(
                r.Role,
                r.Count,
                total > 0 ? (int)Math.Round(r.Count * 100.0 / total) : 0))
            .ToList();

        var statusBars = new List<DashboardBarItem>
        {
            new("Approved", approved, total > 0 ? (int)Math.Round(approved * 100.0 / total) : 0),
            new("Pending", pending, total > 0 ? (int)Math.Round(pending * 100.0 / total) : 0),
            new("Rejected", rejected, total > 0 ? (int)Math.Round(rejected * 100.0 / total) : 0)
        };

        var topLinks = linkSummaries
            .OrderByDescending(l => l.Status == LinkStatus.Open)
            .ThenByDescending(l => l.ActiveCount)
            .Take(5)
            .ToList();

        var recentLogs = await db.AuditLogs
            .AsNoTracking()
            .Include(a => a.Admin)
            .OrderByDescending(a => a.AtUtc)
            .ThenByDescending(a => a.AuditId)
            .Take(8)
            .Select(a => new DashboardRecentAudit(
                a.AtUtc,
                a.Admin != null ? a.Admin.Username : "system",
                a.Action,
                a.EntityType,
                a.EntityId))
            .ToListAsync(cancellationToken);

        return new DashboardViewModel(
            tournamentCount,
            links.Count,
            openLinkCount,
            total,
            pending,
            approved,
            rejected,
            dupJerseyCount,
            activeStaffCount,
            purgedLinksNotice,
            roleBars,
            statusBars,
            topLinks,
            recentLogs);
    }
}
