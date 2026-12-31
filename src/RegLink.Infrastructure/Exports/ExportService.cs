using System.Globalization;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using QuestPDF.Drawing;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using RegLink.Application.Models;
using RegLink.Application.Services;
using RegLink.Domain.Enums;
using RegLink.Domain.Helpers;
using RegLink.Infrastructure.Persistence;
using SkiaSharp;

namespace RegLink.Infrastructure.Exports;

public sealed class ExportService(
    RegLinkDbContext db,
    IFileStorageService fileStorage,
    IAuditService audit,
    ILogger<ExportService> logger) : IExportService
{
    private static readonly object FontLock = new();
    private static bool _pdfInitialized;

    public async Task<ExportFileResult> ExportExcelAsync(
        int linkId,
        ExportFilterMode filterMode,
        int adminId,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        var link = await db.RegistrationLinks
            .AsNoTracking()
            .Include(l => l.Tournament)
            .FirstOrDefaultAsync(l => l.LinkId == linkId, cancellationToken);

        if (link is null)
        {
            return new ExportFileResult(false, null, null, null, "Registration link not found.");
        }

        var rows = await LoadRowsAsync(linkId, filterMode, cancellationToken);
        var nowUtc = IstTime.UtcNow;
        var ageOn = link.AgeOnDate ?? IstTime.TodayIst(nowUtc);

        var dupJerseySet = rows
            .Where(r => r.Status != RegistrationStatus.Rejected)
            .GroupBy(r => r.TshirtNumber)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToHashSet();

        using var wb = new XLWorkbook();

        // SHEET 1: Registrations (flat columns ready for cricket scoring app import)
        var ws = wb.Worksheets.Add("Registrations");
        string[] headers =
        [
            "S.No", "REG No", "Status", "Full Name", "Contact No", "Date of Birth", "Age",
            "Player Role", "Belongs From", "City", "Age Category", "Played Before",
            "Has CricHeroes", "CricHeroes Mobile", "Achievements", "Address",
            "T-Shirt Name", "T-Shirt Number", "T-Shirt Size", "Lower Waist (in)",
            "Lower Length (in)", "Duplicate Jersey", "Submitted (IST)", "Review Reason"
        ];

        for (var c = 0; c < headers.Length; c++)
        {
            var cell = ws.Cell(1, c + 1);
            cell.Value = headers[c];
        }

        var headerRange = ws.Range(1, 1, 1, headers.Length);
        headerRange.Style.Font.Bold = true;
        headerRange.Style.Font.FontColor = XLColor.White;
        headerRange.Style.Fill.BackgroundColor = XLColor.FromHtml("#0f4d31");
        headerRange.Style.Alignment.Vertical = XLAlignmentVerticalValues.Center;
        ws.Row(1).Height = 24;

        for (var i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            var rowIdx = i + 2;
            var age = AgeCalculator.CalculateCompletedYears(r.DateOfBirth, ageOn);
            var isDup = r.Status != RegistrationStatus.Rejected && dupJerseySet.Contains(r.TshirtNumber);

            ws.Cell(rowIdx, 1).Value = i + 1;
            ws.Cell(rowIdx, 2).Value = $"REG-{r.RegNumber:D4}";
            ws.Cell(rowIdx, 3).Value = r.Status.ToDbValue();
            ws.Cell(rowIdx, 4).Value = ExcelSanitizer.Sanitize(r.FullName);
            ws.Cell(rowIdx, 5).Value = $"'{r.ContactNo}"; // Preserve as text
            ws.Cell(rowIdx, 6).Value = r.DateOfBirth.ToDateTime(TimeOnly.MinValue);
            ws.Cell(rowIdx, 6).Style.DateFormat.Format = "dd-MMM-yyyy";
            ws.Cell(rowIdx, 7).Value = age;
            ws.Cell(rowIdx, 8).Value = ExcelSanitizer.Sanitize(r.PlayerRole);
            ws.Cell(rowIdx, 9).Value = ExcelSanitizer.Sanitize(r.BelongsFrom);
            ws.Cell(rowIdx, 10).Value = ExcelSanitizer.Sanitize(r.Taluka);
            ws.Cell(rowIdx, 11).Value = ExcelSanitizer.Sanitize(r.AgeCategory);
            ws.Cell(rowIdx, 12).Value = r.PlayedBefore.HasValue ? (r.PlayedBefore.Value ? "Yes" : "No") : "";
            ws.Cell(rowIdx, 13).Value = r.HasCricHeroes ? "Yes" : "No";
            ws.Cell(rowIdx, 14).Value = r.CricHeroesMobile is not null ? $"'{r.CricHeroesMobile}" : "";
            ws.Cell(rowIdx, 15).Value = ExcelSanitizer.Sanitize(r.Achievements);
            ws.Cell(rowIdx, 16).Value = ExcelSanitizer.Sanitize(r.Address);
            ws.Cell(rowIdx, 17).Value = ExcelSanitizer.Sanitize(r.TshirtName);
            ws.Cell(rowIdx, 18).Value = r.TshirtNumber;
            ws.Cell(rowIdx, 19).Value = ExcelSanitizer.Sanitize(r.TshirtSize);
            ws.Cell(rowIdx, 20).Value = r.LowerWaistSize;
            ws.Cell(rowIdx, 21).Value = r.LowerHeight;
            ws.Cell(rowIdx, 22).Value = isDup ? "YES" : "";
            ws.Cell(rowIdx, 23).Value = IstTime.ToIst(r.SubmittedAtUtc);
            ws.Cell(rowIdx, 23).Style.DateFormat.Format = "dd-MMM-yyyy hh:mm AM/PM";
            ws.Cell(rowIdx, 24).Value = ExcelSanitizer.Sanitize(r.ReviewReason);
        }

        ws.SheetView.FreezeRows(1);
        if (rows.Count > 0)
        {
            ws.Range(1, 1, rows.Count + 1, headers.Length).SetAutoFilter();
        }
        // Cap auto-fit scan to keep 5,000-row exports fast & low-memory.
        if (rows.Count <= 1000)
        {
            ws.Columns().AdjustToContents(1, Math.Min(rows.Count + 1, 200), 8, 42);
        }
        else
        {
            double[] widths = [7, 11, 11, 24, 14, 14, 6, 15, 18, 16, 16, 12, 13, 15, 28, 32, 16, 13, 12, 13, 13, 13, 21, 22];
            for (var c = 0; c < widths.Length; c++)
            {
                ws.Column(c + 1).Width = widths[c];
            }
        }

        // SHEET 2: Summary
        var wsSum = wb.Worksheets.Add("Summary");
        wsSum.Cell(1, 1).Value = "Tournament:";
        wsSum.Cell(1, 2).Value = ExcelSanitizer.Sanitize(link.Tournament.Name);
        wsSum.Cell(2, 1).Value = "Link:";
        wsSum.Cell(2, 2).Value = ExcelSanitizer.Sanitize(link.Title);
        wsSum.Cell(3, 1).Value = "Exported (IST):";
        wsSum.Cell(3, 2).Value = IstTime.FormatIst(nowUtc);
        wsSum.Cell(4, 1).Value = "Filter:";
        wsSum.Cell(4, 2).Value = DescribeFilter(filterMode);
        wsSum.Cell(5, 1).Value = "Total Players:";
        wsSum.Cell(5, 2).Value = rows.Count;
        wsSum.Range(1, 1, 5, 1).Style.Font.Bold = true;

        var rowCursor = 7;
        rowCursor = WriteSummarySection(wsSum, rowCursor, "By Status",
            rows.GroupBy(r => r.Status.ToDbValue()).OrderBy(g => g.Key).Select(g => (g.Key, g.Count())));
        rowCursor = WriteSummarySection(wsSum, rowCursor, "By Player Role",
            rows.GroupBy(r => r.PlayerRole).OrderByDescending(g => g.Count()).Select(g => (g.Key, g.Count())));
        rowCursor = WriteSummarySection(wsSum, rowCursor, "By Age Category",
            rows.GroupBy(r => r.AgeCategory).OrderBy(g => g.Key).Select(g => (g.Key, g.Count())));
        rowCursor = WriteSummarySection(wsSum, rowCursor, "By City",
            rows.GroupBy(r => r.Taluka).OrderByDescending(g => g.Count()).Select(g => (g.Key, g.Count())));
        rowCursor = WriteSummarySection(wsSum, rowCursor, "By T-Shirt Size",
            rows.GroupBy(r => r.TshirtSize).OrderBy(g => g.Key).Select(g => (g.Key, g.Count())));

        // Duplicate Jersey Numbers table
        wsSum.Cell(rowCursor, 1).Value = "Duplicate Jersey Numbers";
        wsSum.Range(rowCursor, 1, rowCursor, 3).Style.Font.Bold = true;
        wsSum.Range(rowCursor, 1, rowCursor, 3).Style.Fill.BackgroundColor = XLColor.FromHtml("#fef3c7");
        rowCursor++;
        wsSum.Cell(rowCursor, 1).Value = "Jersey #";
        wsSum.Cell(rowCursor, 2).Value = "Count";
        wsSum.Cell(rowCursor, 3).Value = "Players";
        wsSum.Range(rowCursor, 1, rowCursor, 3).Style.Font.Bold = true;
        rowCursor++;

        var dupGroups = rows
            .Where(r => r.Status != RegistrationStatus.Rejected && dupJerseySet.Contains(r.TshirtNumber))
            .GroupBy(r => r.TshirtNumber)
            .OrderBy(g => g.Key)
            .ToList();

        if (dupGroups.Count == 0)
        {
            wsSum.Cell(rowCursor, 1).Value = "None";
        }
        else
        {
            foreach (var g in dupGroups)
            {
                wsSum.Cell(rowCursor, 1).Value = g.Key;
                wsSum.Cell(rowCursor, 2).Value = g.Count();
                wsSum.Cell(rowCursor, 3).Value = ExcelSanitizer.Sanitize(
                    string.Join(", ", g.Select(p => $"REG-{p.RegNumber:D4} {p.FullName}")));
                rowCursor++;
            }
        }
        wsSum.Column(1).Width = 26;
        wsSum.Column(2).Width = 14;
        wsSum.Column(3).Width = 56;

        // SHEET 3: Jersey Order
        var wsJersey = wb.Worksheets.Add("Jersey order");
        string[] jHeaders = ["REG No", "Name on T-Shirt", "Jersey Number", "T-Shirt Size", "Lower Waist (in)", "Lower Length (in)", "Player Name", "Contact No"];
        for (var c = 0; c < jHeaders.Length; c++)
        {
            wsJersey.Cell(1, c + 1).Value = jHeaders[c];
        }
        var jHeaderRange = wsJersey.Range(1, 1, 1, jHeaders.Length);
        jHeaderRange.Style.Font.Bold = true;
        jHeaderRange.Style.Font.FontColor = XLColor.White;
        jHeaderRange.Style.Fill.BackgroundColor = XLColor.FromHtml("#0f4d31");

        for (var i = 0; i < rows.Count; i++)
        {
            var r = rows[i];
            var idx = i + 2;
            wsJersey.Cell(idx, 1).Value = $"REG-{r.RegNumber:D4}";
            wsJersey.Cell(idx, 2).Value = ExcelSanitizer.Sanitize(r.TshirtName);
            wsJersey.Cell(idx, 3).Value = r.TshirtNumber;
            wsJersey.Cell(idx, 4).Value = ExcelSanitizer.Sanitize(r.TshirtSize);
            wsJersey.Cell(idx, 5).Value = r.LowerWaistSize;
            wsJersey.Cell(idx, 6).Value = r.LowerHeight;
            wsJersey.Cell(idx, 7).Value = ExcelSanitizer.Sanitize(r.FullName);
            wsJersey.Cell(idx, 8).Value = $"'{r.ContactNo}";
        }
        wsJersey.SheetView.FreezeRows(1);
        if (rows.Count > 0)
        {
            wsJersey.Range(1, 1, rows.Count + 1, jHeaders.Length).SetAutoFilter();
        }
        double[] jWidths = [12, 18, 14, 13, 16, 16, 26, 14];
        for (var c = 0; c < jWidths.Length; c++)
        {
            wsJersey.Column(c + 1).Width = jWidths[c];
        }

        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        var bytes = ms.ToArray();

        await audit.LogAsync(
            AuditActions.ExportExcel,
            "RegistrationLink",
            linkId.ToString(CultureInfo.InvariantCulture),
            new { count = rows.Count, filter = filterMode.ToString() },
            adminId,
            ipHash,
            cancellationToken);

        var safeName = ExcelSanitizer.SafeFileNamePart(link.Tournament.Name);
        var datePart = IstTime.ToIst(nowUtc).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return new ExportFileResult(
            true,
            bytes,
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            $"Registrations_{safeName}_{datePart}.xlsx");
    }

    public async Task<ExportFileResult> ExportPdfAsync(
        int linkId,
        ExportFilterMode filterMode,
        int adminId,
        string ipHash,
        CancellationToken cancellationToken = default)
    {
        EnsurePdfInitialized();

        var link = await db.RegistrationLinks
            .AsNoTracking()
            .Include(l => l.Tournament)
            .FirstOrDefaultAsync(l => l.LinkId == linkId, cancellationToken);

        if (link is null)
        {
            return new ExportFileResult(false, null, null, null, "Registration link not found.");
        }

        var rows = await LoadRowsAsync(linkId, filterMode, cancellationToken);
        var nowUtc = IstTime.UtcNow;
        var ageOn = link.AgeOnDate ?? IstTime.TodayIst(nowUtc);
        var exportedText = IstTime.FormatIst(nowUtc);
        var filterLabel = DescribeFilter(filterMode);

        // Downscale photo thumbnails on the fly (max 88x88 JPEG q65) so 300 players stays compact (<15 MB).
        // For huge exports (>1000 rows), omit inline thumbnails to prevent memory/timeout pressure on shared hosting.
        var includeThumbs = rows.Count <= 1000;

        var document = Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(18);
                page.DefaultTextStyle(x => x
                    .FontFamily("Noto Sans", "Noto Sans Devanagari")
                    .FontSize(7.5f)
                    .FontColor("#0f172a"));

                // Repeated header on every page
                page.Header().Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        row.RelativeItem().Column(left =>
                        {
                            left.Item().Text(link.Tournament.Name).FontSize(13).Bold().FontColor("#0f4d31");
                            left.Item().Text($"{link.Title}  •  {filterLabel}").FontSize(8.5f).FontColor("#334155");
                        });
                        row.ConstantItem(200).AlignRight().Column(right =>
                        {
                            right.Item().AlignRight().Text($"Total Players: {rows.Count}").FontSize(9).Bold().FontColor("#0f4d31");
                            right.Item().AlignRight().Text($"Exported: {exportedText}").FontSize(7.5f).FontColor("#64748b");
                        });
                    });
                    col.Item().PaddingTop(4).LineHorizontal(1.5f).LineColor("#e5a91a");
                    col.Item().PaddingBottom(6);
                });

                page.Content().Table(table =>
                {
                    table.ColumnsDefinition(cols =>
                    {
                        cols.ConstantColumn(24);   // S.No
                        cols.ConstantColumn(48);   // REG No
                        if (includeThumbs) cols.ConstantColumn(40); // Photo
                        cols.RelativeColumn(1.55f); // Name
                        cols.RelativeColumn(0.95f); // Role
                        cols.RelativeColumn(1.0f);  // Village
                        cols.RelativeColumn(0.9f);  // Taluka
                        cols.ConstantColumn(58);   // Contact
                        cols.ConstantColumn(60);   // DOB / Age
                        cols.RelativeColumn(0.85f); // Category
                        cols.RelativeColumn(1.1f);  // T-Shirt Name/# /Size
                        cols.ConstantColumn(48);   // Waist/Len
                    });

                    table.Header(header =>
                    {
                        void HeaderCell(string text) => header.Cell()
                            .Background("#0f4d31")
                            .Padding(3.5f)
                            .Text(text).Bold().FontColor("#ffffff").FontSize(7);

                        HeaderCell("#");
                        HeaderCell("REG");
                        if (includeThumbs) HeaderCell("Photo");
                        HeaderCell("Player Name");
                        HeaderCell("Role");
                        HeaderCell("From");
                        HeaderCell("City");
                        HeaderCell("Contact");
                        HeaderCell("DOB / Age");
                        HeaderCell("Category");
                        HeaderCell("Jersey (Name / # / Size)");
                        HeaderCell("W / L (in)");
                    });

                    if (rows.Count == 0)
                    {
                        table.Cell().ColumnSpan(includeThumbs ? 12u : 11u)
                            .Padding(16)
                            .AlignCenter()
                            .Text("No registrations match this filter.")
                            .FontColor("#64748b")
                            .FontSize(9);
                    }
                    else
                    for (var i = 0; i < rows.Count; i++)
                    {
                        var r = rows[i];
                        var bg = i % 2 == 0 ? "#ffffff" : "#f4f8f6";
                        var age = AgeCalculator.CalculateCompletedYears(r.DateOfBirth, ageOn);

                        IContainer DataCell() => table.Cell()
                            .Background(bg)
                            .BorderBottom(0.5f)
                            .BorderColor("#dbe3df")
                            .PaddingVertical(2.5f)
                            .PaddingHorizontal(3)
                            .AlignMiddle();

                        DataCell().Text((i + 1).ToString(CultureInfo.InvariantCulture));
                        DataCell().Text($"REG-{r.RegNumber:D4}").Bold().FontColor("#0f4d31");

                        if (includeThumbs)
                        {
                            var thumb = TryCreateThumbnail(r.PhotoPath);
                            var cell = DataCell().AlignCenter().AlignMiddle();
                            if (thumb is not null)
                            {
                                cell.MaxWidth(32).MaxHeight(32).Image(thumb).FitArea();
                            }
                            else
                            {
                                cell.Text("-").FontColor("#94a3b8");
                            }
                        }

                        DataCell().Text(r.FullName).Bold();
                        DataCell().Text(r.PlayerRole);
                        DataCell().Text(r.BelongsFrom);
                        DataCell().Text(r.Taluka);
                        DataCell().Text(r.ContactNo);
                        DataCell().Text($"{r.DateOfBirth:dd-MM-yy}\n({age} yrs)");
                        DataCell().Text(r.AgeCategory);
                        DataCell().Text($"{r.TshirtName}\n#{r.TshirtNumber} • {r.TshirtSize}");
                        DataCell().Text($"{r.LowerWaistSize:0.#} / {r.LowerHeight:0.#}");
                    }
                });

                page.Footer().AlignCenter().Text(text =>
                {
                    text.Span("CricEntry by SK Solutions  •  Page ").FontSize(7).FontColor("#64748b");
                    text.CurrentPageNumber().FontSize(7).FontColor("#64748b");
                    text.Span(" of ").FontSize(7).FontColor("#64748b");
                    text.TotalPages().FontSize(7).FontColor("#64748b");
                });
            });
        });

        var bytes = document.GeneratePdf();

        await audit.LogAsync(
            AuditActions.ExportPdf,
            "RegistrationLink",
            linkId.ToString(CultureInfo.InvariantCulture),
            new { count = rows.Count, filter = filterMode.ToString(), thumbsIncluded = includeThumbs },
            adminId,
            ipHash,
            cancellationToken);

        var safeName = ExcelSanitizer.SafeFileNamePart(link.Tournament.Name);
        var datePart = IstTime.ToIst(nowUtc).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        return new ExportFileResult(
            true,
            bytes,
            "application/pdf",
            $"Registrations_{safeName}_{datePart}.pdf");
    }

    private async Task<List<Domain.Entities.Registration>> LoadRowsAsync(
        int linkId,
        ExportFilterMode filterMode,
        CancellationToken cancellationToken)
    {
        var query = db.Registrations
            .AsNoTracking()
            .Where(r => r.LinkId == linkId && !r.IsDeleted);

        query = filterMode switch
        {
            ExportFilterMode.Approved => query.Where(r => r.Status == RegistrationStatus.Approved),
            ExportFilterMode.Active => query.Where(r => r.Status != RegistrationStatus.Rejected),
            _ => query
        };

        return await query
            .OrderBy(r => r.RegNumber)
            .ToListAsync(cancellationToken);
    }

    private static int WriteSummarySection(
        IXLWorksheet ws,
        int startRow,
        string title,
        IEnumerable<(string Label, int Count)> items)
    {
        ws.Cell(startRow, 1).Value = title;
        ws.Range(startRow, 1, startRow, 2).Style.Font.Bold = true;
        ws.Range(startRow, 1, startRow, 2).Style.Fill.BackgroundColor = XLColor.FromHtml("#dcfce7");
        startRow++;

        var any = false;
        foreach (var (label, count) in items)
        {
            any = true;
            ws.Cell(startRow, 1).Value = ExcelSanitizer.Sanitize(label);
            ws.Cell(startRow, 2).Value = count;
            startRow++;
        }
        if (!any)
        {
            ws.Cell(startRow, 1).Value = "(none)";
            ws.Cell(startRow, 2).Value = 0;
            startRow++;
        }
        return startRow + 1;
    }

    private static string DescribeFilter(ExportFilterMode mode) => mode switch
    {
        ExportFilterMode.Approved => "Approved only",
        ExportFilterMode.All => "All non-deleted",
        _ => "All non-rejected"
    };

    private byte[]? TryCreateThumbnail(string? relativePhotoPath)
    {
        var fullPath = fileStorage.ResolveAbsolutePath(relativePhotoPath, UploadCategory.Photo);
        if (fullPath is null || !File.Exists(fullPath))
        {
            return null;
        }

        try
        {
            using var original = SKBitmap.Decode(fullPath);
            if (original is null) return null;

            const int maxSide = 88;
            var ratio = Math.Min(maxSide / (float)original.Width, maxSide / (float)original.Height);
            var w = Math.Max(1, (int)Math.Round(original.Width * Math.Min(1f, ratio)));
            var h = Math.Max(1, (int)Math.Round(original.Height * Math.Min(1f, ratio)));

            using var resized = original.Resize(new SKImageInfo(w, h), SKFilterQuality.Medium);
            using var image = SKImage.FromBitmap(resized ?? original);
            using var data = image.Encode(SKEncodedImageFormat.Jpeg, 65);
            return data?.ToArray();
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not generate PDF thumbnail.");
            return null;
        }
    }

    private static void EnsurePdfInitialized()
    {
        if (_pdfInitialized) return;
        lock (FontLock)
        {
            if (_pdfInitialized) return;
            QuestPDF.Settings.License = LicenseType.Community;

            var fontsDir = Path.Combine(AppContext.BaseDirectory, "Fonts");
            if (Directory.Exists(fontsDir))
            {
                foreach (var ttf in Directory.GetFiles(fontsDir, "*.ttf"))
                {
                    using var fs = File.OpenRead(ttf);
                    FontManager.RegisterFont(fs);
                }
            }
            _pdfInitialized = true;
        }
    }
}
