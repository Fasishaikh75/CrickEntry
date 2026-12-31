using RegLink.Application.Models;

namespace RegLink.Application.Services;

public interface IRegistrationSubmissionService
{
    Task<SubmissionResult> SubmitAsync(
        string slug,
        PublicRegistrationInput input,
        UploadFilePayload? photo,
        UploadFilePayload? idDoc,
        string? formToken,
        string ipHash,
        CancellationToken cancellationToken = default);
}
