using System.Globalization;
using Microsoft.EntityFrameworkCore;
using RegLink.Application.Models;
using RegLink.Application.Services;
using RegLink.Domain.Entities;
using RegLink.Domain.Enums;
using RegLink.Domain.Helpers;
using RegLink.Infrastructure.Persistence;

namespace RegLink.Infrastructure.Services;

public sealed class RegistrationManagementService(
    RegLinkDbContext db,
    IAuditService audit) : IRegistrationManagementService
{
    public async Task<RegistrationListResult?> GetListAsync(
        RegistrationFilterQuery query,
        CancellationToken cancellationToken = default)
    {
        var link = await db.RegistrationLinks
            .AsNoTracking()
            .Include(l => l.Tournament)
            .FirstOrDefaultAsync(l => l.LinkId == query.LinkId, cancellationToken);

        if (link is null)
        {
            return null;
        }

        var nowUtc = IstTime.UtcNow;
        var ageOnDate = link.AgeOnDate ?? IstTime.TodayIst(nowUtc);

        var baseQuery = db.Registrations
            .AsNoTracking()
            .Where(r => r.LinkId == query.LinkId && !r.IsDeleted);

        // Compute summary counts across all non-deleted registrations for this link.
        var statusGroups = await baseQuery
            .GroupBy(r => r.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var pending = statusGroups.FirstOrDefault(g => g.Status == RegistrationStatus.Pending)?.Count ?? 0;
        var approved = statusGroups.FirstOrDefault(g => g.Status == RegistrationStatus.Approved)?.Count ?? 0;
        var rejected = statusGroups.FirstOrDefault(g => g.Status == RegistrationStatus.Rejected)?.Count ?? 0;
        var total = pending + approved + rejected;

        // Duplicate jersey numbers within non-deleted, non-rejected entries.
        var duplicateJerseyNumbers = await baseQuery
            .Where(r => r.Status != RegistrationStatus.Rejected)
            .GroupBy(r => r.TshirtNumber)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToListAsync(cancellationToken);

        var dupSet = duplicateJerseyNumbers.ToHashSet();

        // Available filter values.
        var categories = LinkStatusCalculator.DeserializeAgeCategories(link.AgeCategoriesJson)
            .Select(c => c.Name)
            .ToList();
        if (categories.Count == 0)
        {
            categories = ["Open"];
        }
        var sizes = LinkStatusCalculator.DeserializeTshirtSizes(link.TshirtSizesJson);

        // Apply filters.
        var filtered = baseQuery;

        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            var regNoCandidate = ParseRegNumber(term);
            if (regNoCandidate.HasValue)
            {
                filtered = filtered.Where(r =>
                    r.RegNumber == regNoCandidate.Value ||
                    r.FullName.Contains(term) ||
                    r.ContactNo.Contains(term) ||
                    r.Taluka.Contains(term));
            }
            else
            {
                filtered = filtered.Where(r =>
                    r.FullName.Contains(term) ||
                    r.ContactNo.Contains(term) ||
                    r.Taluka.Contains(term) ||
                    r.BelongsFrom.Contains(term));
            }
        }

        if (query.Status.HasValue)
        {
            filtered = filtered.Where(r => r.Status == query.Status.Value);
        }

        if (!string.IsNullOrWhiteSpace(query.Role))
        {
            var role = query.Role.Trim();
            filtered = filtered.Where(r => r.PlayerRole == role);
        }

        if (!string.IsNullOrWhiteSpace(query.AgeCategory))
        {
            var cat = query.AgeCategory.Trim();
            filtered = filtered.Where(r => r.AgeCategory == cat);
        }

        if (!string.IsNullOrWhiteSpace(query.TshirtSize))
        {
            var size = query.TshirtSize.Trim();
            filtered = filtered.Where(r => r.TshirtSize == size);
        }

        if (query.PlayedBefore.HasValue)
        {
            filtered = filtered.Where(r => r.PlayedBefore == query.PlayedBefore.Value);
        }

        if (query.DuplicateJerseyOnly)
        {
            filtered = filtered.Where(r =>
                r.Status != RegistrationStatus.Rejected &&
                duplicateJerseyNumbers.Contains(r.TshirtNumber));
        }

        var pageSize = Math.Clamp(query.PageSize, 10, 200);
        var page = Math.Max(1, query.Page);
        var filteredCount = await filtered.CountAsync(cancellationToken);
        var totalPages = Math.Max(1, (int)Math.Ceiling(filteredCount / (double)pageSize));
        if (page > totalPages) page = totalPages;

        var sorted = (query.SortBy ?? string.Empty).ToLowerInvariant() switch
        {
            "name" => query.SortAsc ? filtered.OrderBy(r => r.FullName) : filtered.OrderByDescending(r => r.FullName),
            "jersey" => query.SortAsc ? filtered.OrderBy(r => r.TshirtNumber) : filtered.OrderByDescending(r => r.TshirtNumber),
            "submitted" => query.SortAsc ? filtered.OrderBy(r => r.SubmittedAtUtc) : filtered.OrderByDescending(r => r.SubmittedAtUtc),
            _ => query.SortAsc ? filtered.OrderBy(r => r.RegNumber) : filtered.OrderByDescending(r => r.RegNumber)
        };

        var rows = await sorted
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(r => new
            {
                r.RegistrationId,
                r.RegNumber,
                r.FullName,
                r.PlayerRole,
                r.BelongsFrom,
                r.Taluka,
                r.ContactNo,
                r.DateOfBirth,
                r.AgeCategory,
                r.PlayedBefore,
                r.TshirtName,
                r.TshirtNumber,
                r.TshirtSize,
                r.Status,
                r.SubmittedAtUtc,
                HasIdDoc = r.IdDocPath != null
            })
            .ToListAsync(cancellationToken);

        var items = rows.Select(r => new RegistrationListItem(
            r.RegistrationId,
            r.RegNumber,
            r.FullName,
            r.PlayerRole,
            r.BelongsFrom,
            r.Taluka,
            r.ContactNo,
            r.DateOfBirth,
            AgeCalculator.CalculateCompletedYears(r.DateOfBirth, ageOnDate),
            r.AgeCategory,
            r.PlayedBefore,
            r.TshirtName,
            r.TshirtNumber,
            r.TshirtSize,
            r.Status,
            r.SubmittedAtUtc,
            r.Status != RegistrationStatus.Rejected && dupSet.Contains(r.TshirtNumber),
            r.HasIdDoc)).ToList();

        return new RegistrationListResult(
            link.LinkId,
            link.Title,
            link.Tournament.Name,
            link.Tournament.EditionNumber,
            link.Slug,
            categories,
            sizes,
            items,
            new RegistrationCounts(total, pending, approved, rejected, duplicateJerseyNumbers.Count),
            page,
            totalPages,
            filteredCount);
    }

    public async Task<(Registration? Entity, bool HasDuplicateJersey, int Age, IReadOnlyList<string> AvailableSizes, IReadOnlyList<string> AvailableCategories)?> GetDetailAsync(
        long registrationId,
        CancellationToken cancellationToken = default)
    {
        var entity = await db.Registrations
            .AsNoTracking()
            .Include(r => r.Link).ThenInclude(l => l.Tournament)
            .Include(r => r.Reviewer)
            .FirstOrDefaultAsync(r => r.RegistrationId == registrationId && !r.IsDeleted, cancellationToken);

        if (entity is null)
        {
            return null;
        }

        var hasDup = entity.Status != RegistrationStatus.Rejected &&
            await db.Registrations.AnyAsync(r =>
                r.LinkId == entity.LinkId &&
                !r.IsDeleted &&
                r.Status != RegistrationStatus.Rejected &&
                r.RegistrationId != entity.RegistrationId &&
                r.TshirtNumber == entity.TshirtNumber,
                cancellationToken);

        var ageOn = entity.Link.AgeOnDate ?? IstTime.TodayIst();
        var age = AgeCalculator.CalculateCompletedYears(entity.DateOfBirth, ageOn);
        var sizes = LinkStatusCalculator.DeserializeTshirtSizes(entity.Link.TshirtSizesJson);
        var categories = LinkStatusCalculator.DeserializeAgeCategories(entity.Link.AgeCategoriesJson)
            .Select(c => c.Name).ToList();
        if (categories.Count == 0) categories = ["Open"];

        return (entity, hasDup, age, sizes, categories);
    }

    public async Task<OperationResult> UpdateStatusAsync(
        long registrationId,
        RegistrationStatus newStatus,
        string? reason,
        int adminId,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        var reg = await db.Registrations
            .FirstOrDefaultAsync(r => r.RegistrationId == registrationId && !r.IsDeleted, cancellationToken);

        if (reg is null)
        {
            return OperationResult.Fail("Registration not found.");
        }

        var trimmedReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        if (trimmedReason is { Length: > 300 })
        {
            return OperationResult.Fail("Reason must be 300 characters or fewer.");
        }

        var oldStatus = reg.Status;
        reg.Status = newStatus;
        reg.ReviewedBy = adminId;
        reg.ReviewedAtUtc = IstTime.UtcNow;
        reg.ReviewReason = trimmedReason;

        await db.SaveChangesAsync(cancellationToken);

        await audit.LogAsync(
            AuditActions.RegistrationStatusChanged,
            "Registration",
            reg.RegistrationId.ToString(CultureInfo.InvariantCulture),
            new { linkId = reg.LinkId, regNo = reg.RegNumber, from = oldStatus.ToDbValue(), to = newStatus.ToDbValue(), reason = trimmedReason },
            adminId,
            ipHash,
            cancellationToken);

        return OperationResult.Ok();
    }

    public async Task<(OperationResult Result, int UpdatedCount)> BulkUpdateStatusAsync(
        int linkId,
        IReadOnlyCollection<long> ids,
        RegistrationStatus newStatus,
        string? reason,
        int adminId,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        if (ids.Count == 0)
        {
            return (OperationResult.Fail("Select at least one registration."), 0);
        }

        var trimmedReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        if (trimmedReason is { Length: > 300 })
        {
            return (OperationResult.Fail("Reason must be 300 characters or fewer."), 0);
        }

        var regs = await db.Registrations
            .Where(r => r.LinkId == linkId && !r.IsDeleted && ids.Contains(r.RegistrationId))
            .ToListAsync(cancellationToken);

        if (regs.Count == 0)
        {
            return (OperationResult.Fail("No matching registrations found."), 0);
        }

        var now = IstTime.UtcNow;
        foreach (var reg in regs)
        {
            reg.Status = newStatus;
            reg.ReviewedBy = adminId;
            reg.ReviewedAtUtc = now;
            reg.ReviewReason = trimmedReason;
        }

        await db.SaveChangesAsync(cancellationToken);

        await audit.LogAsync(
            AuditActions.RegistrationStatusChanged,
            "RegistrationLink",
            linkId.ToString(CultureInfo.InvariantCulture),
            new { bulk = true, count = regs.Count, to = newStatus.ToDbValue(), reason = trimmedReason },
            adminId,
            ipHash,
            cancellationToken);

        return (OperationResult.Ok(), regs.Count);
    }

    public async Task<OperationResult> EditAsync(
        long registrationId,
        RegistrationEditInput input,
        int adminId,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        var reg = await db.Registrations
            .Include(r => r.Link).ThenInclude(l => l.Tournament)
            .FirstOrDefaultAsync(r => r.RegistrationId == registrationId && !r.IsDeleted, cancellationToken);

        if (reg is null)
        {
            return OperationResult.Fail("Registration not found.");
        }

        var contact = PhoneNormalizer.Normalize(input.ContactNo);
        if (!PhoneNormalizer.IsValidIndianMobile(contact))
        {
            return OperationResult.Fail("Contact number must be a valid 10-digit Indian mobile number.");
        }

        string? cricMobile = null;
        if (input.HasCricHeroes)
        {
            cricMobile = PhoneNormalizer.Normalize(input.CricHeroesMobile);
            if (!PhoneNormalizer.IsValidIndianMobile(cricMobile))
            {
                return OperationResult.Fail("CricHeroes mobile must be a valid 10-digit Indian mobile number.");
            }
        }

        var duplicateExists = await db.Registrations.AnyAsync(r =>
            r.LinkId == reg.LinkId &&
            !r.IsDeleted &&
            r.RegistrationId != reg.RegistrationId &&
            r.ContactNo == contact,
            cancellationToken);
        if (duplicateExists)
        {
            return OperationResult.Fail("Another active registration on this link already uses that contact number.");
        }

        if (!PlayerRoleValues.All.Contains(input.PlayerRole?.Trim() ?? string.Empty))
        {
            return OperationResult.Fail("Invalid player role.");
        }

        if (input.TshirtNumber is < 0 or > 999)
        {
            return OperationResult.Fail("T-shirt number must be between 0 and 999.");
        }

        if (input.LowerWaistSize is < 20m or > 60m)
        {
            return OperationResult.Fail("Waist size must be between 20 and 60 inches.");
        }

        if (input.LowerHeight is < 25m or > 50m)
        {
            return OperationResult.Fail("Lower length must be between 25 and 50 inches.");
        }

        reg.BelongsFrom = string.IsNullOrWhiteSpace(input.BelongsFrom) ? reg.BelongsFrom : input.BelongsFrom.Trim();
        reg.Taluka = (input.Taluka ?? string.Empty).Trim();
        reg.FullName = (input.FullName ?? string.Empty).Trim();
        reg.PlayerRole = input.PlayerRole!.Trim();
        reg.DateOfBirth = input.DateOfBirth;
        reg.AgeCategory = (input.AgeCategory ?? string.Empty).Trim();
        reg.PlayedBefore = reg.Link.Tournament.EditionNumber >= 2 ? input.PlayedBefore : null;
        reg.ContactNo = contact;
        reg.HasCricHeroes = input.HasCricHeroes;
        reg.CricHeroesMobile = cricMobile;
        reg.Achievements = string.IsNullOrWhiteSpace(input.Achievements) ? null : input.Achievements.Trim();
        reg.Address = (input.Address ?? string.Empty).Trim();
        reg.TshirtName = (input.TshirtName ?? string.Empty).Trim().ToUpperInvariant();
        reg.TshirtNumber = input.TshirtNumber;
        reg.TshirtSize = (input.TshirtSize ?? string.Empty).Trim();
        reg.LowerWaistSize = input.LowerWaistSize;
        reg.LowerHeight = input.LowerHeight;

        await db.SaveChangesAsync(cancellationToken);

        await audit.LogAsync(
            AuditActions.RegistrationEdited,
            "Registration",
            reg.RegistrationId.ToString(CultureInfo.InvariantCulture),
            new { linkId = reg.LinkId, regNo = reg.RegNumber },
            adminId,
            ipHash,
            cancellationToken);

        return OperationResult.Ok();
    }

    public async Task<OperationResult> SoftDeleteAsync(
        long registrationId,
        int adminId,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        var reg = await db.Registrations
            .FirstOrDefaultAsync(r => r.RegistrationId == registrationId && !r.IsDeleted, cancellationToken);

        if (reg is null)
        {
            return OperationResult.Fail("Registration not found.");
        }

        reg.IsDeleted = true;
        await db.SaveChangesAsync(cancellationToken);

        await audit.LogAsync(
            AuditActions.RegistrationDeleted,
            "Registration",
            reg.RegistrationId.ToString(CultureInfo.InvariantCulture),
            new { linkId = reg.LinkId, regNo = reg.RegNumber },
            adminId,
            ipHash,
            cancellationToken);

        return OperationResult.Ok();
    }

    private static int? ParseRegNumber(string term)
    {
        var upper = term.ToUpperInvariant();
        if (upper.StartsWith("REG-", StringComparison.Ordinal))
        {
            upper = upper[4..];
        }

        return int.TryParse(upper, NumberStyles.Integer, CultureInfo.InvariantCulture, out var num) && num > 0
            ? num
            : null;
    }
}
