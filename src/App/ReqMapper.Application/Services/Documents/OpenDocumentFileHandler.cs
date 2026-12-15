using ReqMapper.Application.Contracts.Models.Documents;
using ReqMapper.Application.Contracts.Repositories.Documents;
using ReqMapper.Application.Contracts.Services.Documents;
using ReqMapper.Application.Helpers.Documents;
using ReqMapper.Application.Models.Documents;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Services.Documents;

/// <summary>
/// Opens the original file of a document so it can be saved, at any status: the file exists from
/// the upload on. Returns NotFound for a document that is missing, another owner's or another
/// project's, and <see cref="DocumentErrors.FileMissing"/> when the file is gone from disk. The
/// content type comes from the bytes, never from the name: only PDF, Word and PowerPoint get their
/// own type; text and everything else is <c>application/octet-stream</c>, so no browser renders
/// an uploaded file as a page.
/// </summary>
public sealed class OpenDocumentFileHandler(
    IRequirementsDocumentRepository documents,
    IDocumentFileStore fileStore,
    DocumentContentInspector inspector)
{
    private const string PdfContentType = "application/pdf";
    private const string WordContentType = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";
    private const string PowerPointContentType = "application/vnd.openxmlformats-officedocument.presentationml.presentation";
    private const string UnknownContentType = "application/octet-stream";
    private const string PastedTextExtension = ".txt";

    public async Task<Result<DocumentFile>> HandleAsync(OpenDocumentFileQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        Result<RequirementsDocument> found =
            await documents.FindInProjectAsync(query.ProjectId, query.DocumentId, cancellationToken);
        if (found.IsFailure)
        {
            return Result.Failure<DocumentFile>(found.Errors);
        }

        Stream? content = fileStore.TryOpenRead(found.Value.Id);
        if (content is null)
        {
            return Result.Failure<DocumentFile>(DocumentErrors.FileMissing);
        }

        try
        {
            string contentType = await ContentTypeOfAsync(content, cancellationToken);
            content.Position = 0;

            return Result.Success(new DocumentFile(content, contentType, FileNameOf(found.Value)));
        }
        catch
        {
            await content.DisposeAsync();
            throw;
        }
    }

    // A file the inspector refuses (an old Office file, a package over the limits) can still be saved.
    private async Task<string> ContentTypeOfAsync(Stream content, CancellationToken cancellationToken)
    {
        Result<ContentSignature> inspected = await inspector.InspectAsync(content, cancellationToken);

        return inspected.IsFailure
            ? UnknownContentType
            : inspected.Value switch
            {
                ContentSignature.Pdf => PdfContentType,
                ContentSignature.WordDocument => WordContentType,
                ContentSignature.PowerPointPresentation => PowerPointContentType,
                _ => UnknownContentType,
            };
    }

    private static string FileNameOf(RequirementsDocument document) =>
        document.Source == DocumentSource.Pasted
            ? document.DisplayFileName.Value + PastedTextExtension
            : document.DisplayFileName.Value;
}
