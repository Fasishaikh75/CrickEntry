using RegLink.Application.Models;

namespace RegLink.Application.Services;

public interface IExportService
{
    Task<ExportFileResult> ExportExcelAsync(int linkId, ExportFilterMode filterMode, int adminId, string ipHash, CancellationToken cancellationToken = default);
    Task<ExportFileResult> ExportPdfAsync(int linkId, ExportFilterMode filterMode, int adminId, string ipHash, CancellationToken cancellationToken = default);
}
