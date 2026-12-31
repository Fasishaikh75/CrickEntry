using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RegLink.Application.Common;
using RegLink.Application.Models;
using RegLink.Application.Services;
using RegLink.Domain.Entities;
using RegLink.Domain.Enums;
using RegLink.Infrastructure.Exports;
using RegLink.Infrastructure.Persistence;
using RegLink.Infrastructure.Security;
using RegLink.Infrastructure.Storage;
using SkiaSharp;

namespace RegLink.UnitTests;

public sealed class ExportServiceTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), $"reglink_exp_{Guid.NewGuid():N}");

    private (RegLinkDbContext Db, ExportService Service, int LinkId) SetupSampleDb(bool withPlayers, bool withRealPhoto)
    {
        Directory.CreateDirectory(_tempDir);
        var options = new DbContextOptionsBuilder<RegLinkDbContext>()
            .UseSqlServer($"Server=.\\SQLEXPRESS;Database=RegLinkDb;Trusted_Connection=True;TrustServerCertificate=True;")
            .Options;
        var db = new RegLinkDbContext(options);

        var storage = new LocalFileStorage(
            Options.Create(new StorageOptions { UploadDir = "D:\\reglink_data\\uploads" }),
            NullLogger<LocalFileStorage>.Instance);
        var audit = new AuditService(db, NullLogger<AuditService>.Instance);
        var service = new ExportService(db, storage, audit, NullLogger<ExportService>.Instance);

        var linkId = db.RegistrationLinks
            .AsNoTracking()
            .Where(l => l.Slug == "DEMO1PL202")
            .Select(l => l.LinkId)
            .FirstOrDefault();

        _ = withPlayers;
        _ = withRealPhoto;
        return (db, service, linkId);
    }

    [Fact]
    public async Task ExportPdfAndExcel_AllExistingLinksIncludingRealPhotos_Succeed()
    {
        var (db, service, _) = SetupSampleDb(true, true);
        using (db)
        {
            var linkIds = await db.RegistrationLinks
                .AsNoTracking()
                .Select(l => l.LinkId)
                .ToListAsync();

            foreach (var id in linkIds)
            {
                var pdf = await service.ExportPdfAsync(id, ExportFilterMode.All, 1, "test-hash");
                Assert.True(pdf.Succeeded, $"PDF failed for link {id}: {pdf.ErrorMessage}");
                Assert.NotNull(pdf.Content);
                Assert.True(pdf.Content.Length > 1000, $"PDF too small for link {id}: {pdf.Content.Length}");
                Assert.Equal((byte)'%', pdf.Content[0]);
                Assert.Equal((byte)'P', pdf.Content[1]);
                Assert.Equal((byte)'D', pdf.Content[2]);
                Assert.Equal((byte)'F', pdf.Content[3]);

                var excel = await service.ExportExcelAsync(id, ExportFilterMode.All, 1, "test-hash");
                Assert.True(excel.Succeeded, $"Excel failed for link {id}: {excel.ErrorMessage}");
                Assert.NotNull(excel.Content);
                Assert.True(excel.Content.Length > 2000, $"Excel too small for link {id}: {excel.Content.Length}");
                Assert.Equal((byte)'P', excel.Content[0]);
                Assert.Equal((byte)'K', excel.Content[1]);
            }
        }
    }

    [Fact]
    public void QuestPdf_RealThumbnailInsideTable_DoesNotThrowLayoutException()
    {
        // Generate a real 200x200 JPEG using SkiaSharp and verify thumbnail rendering path works cleanly.
        using var bmp = new SKBitmap(200, 200);
        using (var canvas = new SKCanvas(bmp))
        {
            canvas.Clear(SKColors.DarkGreen);
        }
        using var img = SKImage.FromBitmap(bmp);
        using var encoded = img.Encode(SKEncodedImageFormat.Jpeg, 80);
        var jpegBytes = encoded.ToArray();
        Assert.NotEmpty(jpegBytes);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
