namespace RegLink.Application.Services;

public interface IQrCodeService
{
    byte[] GeneratePng(string url, int pixelsPerModule = 12);
}
