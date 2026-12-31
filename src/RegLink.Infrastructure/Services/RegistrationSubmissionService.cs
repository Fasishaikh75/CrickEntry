using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RegLink.Application.Common;
using RegLink.Application.Models;
using RegLink.Application.Services;
using RegLink.Application.Validators;
using RegLink.Domain.Entities;
using RegLink.Domain.Enums;
using RegLink.Domain.Helpers;
using RegLink.Infrastructure.Persistence;

namespace RegLink.Infrastructure.Services;

public sealed class RegistrationSubmissionService(
    RegLinkDbContext db,
    IFileStorageService fileStorage,
    IFormTokenService formTokens,
    IOptions<RegistrationOptions> regOptions) : IRegistrationSubmissionService
{
    private readonly RegistrationOptions _options = regOptions.Value;

    public async Task<SubmissionResult> SubmitAsync(
        string slug,
        PublicRegistrationInput input,
        UploadFilePayload? photo,
        UploadFilePayload? idDoc,
        string? formToken,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        var link = await db.RegistrationLinks
            .AsNoTracking()
            .Include(l => l.Tournament)
            .FirstOrDefaultAsync(l => l.Slug == slug, cancellationToken);

        if (link is null || link.IsArchived)
        {
            return new SubmissionResult(SubmissionOutcome.NotFound);
        }

        // Honeypot check (bots fill hidden field).
        if (!string.IsNullOrWhiteSpace(input.Website))
        {
            return new SubmissionResult(
                SubmissionOutcome.BotRejected,
                ErrorMessage: "Unable to accept this submission. Please reload the page and try again.");
        }

        var nowUtc = IstTime.UtcNow;
        var timing = formTokens.UnprotectFormTiming(formToken, link.LinkId);

        // Minimum form-fill time check when timing token is present.
        if (timing is not null && _options.MinFormFillSeconds > 0 &&
            (nowUtc - timing.LoadedAtUtc).TotalSeconds < _options.MinFormFillSeconds)
        {
            return new SubmissionResult(
                SubmissionOutcome.BotRejected,
                ErrorMessage: "Please take a moment to review your details before submitting.");
        }

        var initialCount = await db.Registrations
            .CountAsync(r => r.LinkId == link.LinkId && !r.IsDeleted, cancellationToken);

        var canAccept = LinkStatusCalculator.CanAcceptSubmission(
            link.IsOpen,
            link.OpensAtUtc,
            link.ExpiresAtUtc,
            link.MaxRegistrations,
            initialCount,
            nowUtc,
            timing?.LoadedAtUtc,
            _options.ExpiryGraceSeconds);

        if (!canAccept)
        {
            var status = LinkStatusCalculator.ComputeStatus(
                link.IsOpen, link.OpensAtUtc, link.ExpiresAtUtc, link.MaxRegistrations, initialCount, nowUtc);
            return new SubmissionResult(
                SubmissionOutcome.LinkUnavailable,
                UnavailableStatus: status,
                TournamentName: link.Tournament.Name,
                LinkTitle: link.Title);
        }

        // Build validation context from link snapshot.
        var todayIst = IstTime.TodayIst(nowUtc);
        var ageCategories = LinkStatusCalculator.DeserializeAgeCategories(link.AgeCategoriesJson);
        var tshirtSizes = LinkStatusCalculator.DeserializeTshirtSizes(link.TshirtSizesJson);
        var ageOnDate = link.AgeOnDate ?? todayIst;

        var ctx = new PublicRegistrationContext(
            link.Tournament.EditionNumber,
            ageCategories,
            ageOnDate,
            tshirtSizes,
            link.IdDocMode,
            link.IdDocLabel,
            todayIst);

        var validator = new PublicRegistrationValidator(ctx);
        var validation = await validator.ValidateAsync(input, cancellationToken);
        var fieldErrors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var failure in validation.Errors)
        {
            fieldErrors.TryAdd(failure.PropertyName, failure.ErrorMessage);
        }

        if (photo is null || photo.Length <= 0)
        {
            fieldErrors.TryAdd("Photo", "Please upload your photo (JPG, PNG, or WEBP, max 3 MB).");
        }

        if (link.IdDocMode == IdDocMode.Required && (idDoc is null || idDoc.Length <= 0))
        {
            fieldErrors.TryAdd("IdDoc", $"Please upload your {link.IdDocLabel} (JPG, PNG, WEBP, or PDF, max 5 MB).");
        }

        if (fieldErrors.Count > 0)
        {
            return new SubmissionResult(SubmissionOutcome.ValidationError, FieldErrors: fieldErrors);
        }

        var normalizedPhone = PhoneNormalizer.Normalize(input.ContactNo);
        var normalizedCricHeroes = input.HasCricHeroes
            ? PhoneNormalizer.Normalize(input.CricHeroesMobile)
            : null;

        // Fast duplicate check before writing uploaded files to disk.
        var existingSubmittedAt = await db.Registrations
            .AsNoTracking()
            .Where(r => r.LinkId == link.LinkId && r.ContactNo == normalizedPhone && !r.IsDeleted)
            .Select(r => (DateTime?)r.SubmittedAtUtc)
            .FirstOrDefaultAsync(cancellationToken);

        if (existingSubmittedAt.HasValue)
        {
            return new SubmissionResult(
                SubmissionOutcome.DuplicatePhone,
                DuplicateSubmittedIst: IstTime.FormatIst(existingSubmittedAt.Value),
                ErrorMessage: $"This mobile number is already registered for this link (submitted on {IstTime.FormatIst(existingSubmittedAt.Value)}).");
        }

        // Save files BEFORE DB insert inside try/catch so any failure cleans up orphans.
        string? savedPhotoPath = null;
        string? savedIdDocPath = null;

        try
        {
            var photoSave = await fileStorage.SaveAsync(photo!, UploadCategory.Photo, cancellationToken);
            if (!photoSave.Succeeded)
            {
                fieldErrors["Photo"] = photoSave.ErrorMessage ?? "Invalid photo file.";
                return new SubmissionResult(SubmissionOutcome.ValidationError, FieldErrors: fieldErrors);
            }
            savedPhotoPath = photoSave.RelativePath;

            if (link.IdDocMode != IdDocMode.Off && idDoc is { Length: > 0 })
            {
                var docSave = await fileStorage.SaveAsync(idDoc, UploadCategory.IdDocument, cancellationToken);
                if (!docSave.Succeeded)
                {
                    fileStorage.TryDelete(savedPhotoPath, UploadCategory.Photo);
                    fieldErrors["IdDoc"] = docSave.ErrorMessage ?? $"Invalid {link.IdDocLabel} file.";
                    return new SubmissionResult(SubmissionOutcome.ValidationError, FieldErrors: fieldErrors);
                }
                savedIdDocPath = docSave.RelativePath;
            }

            // Race-safe registration number generation + max check inside UPDLOCK/HOLDLOCK transaction.
            var strategy = db.Database.CreateExecutionStrategy();
            var txResult = await strategy.ExecuteAsync(async () =>
            {
                await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, cancellationToken);

                // Acquire row update lock on the link row so concurrent submissions serialize cleanly.
                var lockedLink = await db.RegistrationLinks
                    .FromSqlInterpolated(
                        $"SELECT * FROM [RegistrationLinks] WITH (UPDLOCK, HOLDLOCK) WHERE [link_id] = {link.LinkId}")
                    .Include(l => l.Tournament)
                    .FirstAsync(cancellationToken);

                var currentUtc = IstTime.UtcNow;
                var activeCount = await db.Registrations
                    .CountAsync(r => r.LinkId == lockedLink.LinkId && !r.IsDeleted, cancellationToken);

                if (lockedLink.IsArchived || !LinkStatusCalculator.CanAcceptSubmission(
                        lockedLink.IsOpen,
                        lockedLink.OpensAtUtc,
                        lockedLink.ExpiresAtUtc,
                        lockedLink.MaxRegistrations,
                        activeCount,
                        currentUtc,
                        timing?.LoadedAtUtc,
                        _options.ExpiryGraceSeconds))
                {
                    await tx.RollbackAsync(cancellationToken);
                    var st = LinkStatusCalculator.ComputeStatus(
                        lockedLink.IsOpen, lockedLink.OpensAtUtc, lockedLink.ExpiresAtUtc,
                        lockedLink.MaxRegistrations, activeCount, currentUtc);
                    return new SubmissionResult(
                        SubmissionOutcome.LinkUnavailable,
                        UnavailableStatus: st,
                        TournamentName: lockedLink.Tournament.Name,
                        LinkTitle: lockedLink.Title);
                }

                var assignedRegNo = lockedLink.NextRegNumber;
                lockedLink.NextRegNumber = assignedRegNo + 1;

                var registration = new Registration
                {
                    LinkId = lockedLink.LinkId,
                    RegNumber = assignedRegNo,
                    BelongsFrom = (input.BelongsFrom ?? string.Empty).Trim(),
                    Taluka = (input.Taluka ?? string.Empty).Trim(),
                    FullName = input.FullName.Trim(),
                    PlayerRole = input.PlayerRole.Trim(),
                    DateOfBirth = input.DateOfBirth!.Value,
                    AgeCategory = input.AgeCategory.Trim(),
                    // Server enforces edition rule: store NULL when edition < 2 regardless of posted payload.
                    PlayedBefore = lockedLink.Tournament.EditionNumber >= 2 ? input.PlayedBefore : null,
                    ContactNo = normalizedPhone,
                    HasCricHeroes = input.HasCricHeroes,
                    CricHeroesMobile = normalizedCricHeroes,
                    Achievements = string.IsNullOrWhiteSpace(input.Achievements) ? null : input.Achievements.Trim(),
                    Address = input.Address.Trim(),
                    TshirtName = input.TshirtName.Trim().ToUpperInvariant(),
                    TshirtNumber = input.TshirtNumber!.Value,
                    TshirtSize = input.TshirtSize.Trim(),
                    LowerWaistSize = input.LowerWaistSize!.Value,
                    LowerHeight = input.LowerHeight!.Value,
                    PhotoPath = savedPhotoPath!,
                    IdDocPath = savedIdDocPath,
                    ConsentGiven = true,
                    ConsentAtUtc = currentUtc,
                    Status = RegistrationStatus.Pending,
                    IsDeleted = false,
                    SubmittedAtUtc = currentUtc,
                    IpHash = ipHash
                };

                db.Registrations.Add(registration);
                await db.SaveChangesAsync(cancellationToken);
                await tx.CommitAsync(cancellationToken);

                return new SubmissionResult(
                    SubmissionOutcome.Success,
                    RegNumber: assignedRegNo,
                    SubmittedAtUtc: currentUtc,
                    TournamentName: lockedLink.Tournament.Name,
                    LinkTitle: lockedLink.Title);
            });

            if (txResult.Outcome != SubmissionOutcome.Success)
            {
                fileStorage.TryDelete(savedPhotoPath, UploadCategory.Photo);
                fileStorage.TryDelete(savedIdDocPath, UploadCategory.IdDocument);
            }

            return txResult;
        }
        catch (DbUpdateException ex) when (IsUniqueConstraintViolation(ex))
        {
            fileStorage.TryDelete(savedPhotoPath, UploadCategory.Photo);
            fileStorage.TryDelete(savedIdDocPath, UploadCategory.IdDocument);

            var dupDate = await db.Registrations
                .AsNoTracking()
                .Where(r => r.LinkId == link.LinkId && r.ContactNo == normalizedPhone && !r.IsDeleted)
                .Select(r => (DateTime?)r.SubmittedAtUtc)
                .FirstOrDefaultAsync(cancellationToken);

            var dateText = dupDate.HasValue ? IstTime.FormatIst(dupDate.Value) : "earlier";
            return new SubmissionResult(
                SubmissionOutcome.DuplicatePhone,
                DuplicateSubmittedIst: dateText,
                ErrorMessage: $"This mobile number is already registered for this link (submitted on {dateText}).");
        }
        catch
        {
            fileStorage.TryDelete(savedPhotoPath, UploadCategory.Photo);
            fileStorage.TryDelete(savedIdDocPath, UploadCategory.IdDocument);
            throw;
        }
    }

    private static bool IsUniqueConstraintViolation(DbUpdateException ex) =>
        ex.InnerException is SqlException sqlEx && (sqlEx.Number == 2601 || sqlEx.Number == 2627);
}
