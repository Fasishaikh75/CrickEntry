using QRCoder;
using RegLink.Application.Services;

namespace RegLink.Infrastructure.Qr;

/// <summary>
/// Fully managed PNG QR generator (no System.Drawing.Common dependency).
/// </summary>
public sealed class QrCodeService : IQrCodeService
{
    public byte[] GeneratePng(string url, int pixelsPerModule = 12)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(url, QRCodeGenerator.ECCLevel.Q);
        var qrCode = new PngByteQRCode(data);
        return qrCode.GetGraphic(pixelsPerModule);
    }
}
