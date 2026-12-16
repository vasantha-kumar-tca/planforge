using PlanForge.Application.Contracts.Models.Documents;
using PlanForge.Application.Contracts.Repositories.Documents;
using PlanForge.Application.Contracts.Services.Documents;
using PlanForge.Application.Helpers.Documents;
using PlanForge.Application.Models.Documents;
using PlanForge.Domain.Documents;
using PlanForge.Domain.Results;

namespace PlanForge.Application.Services.Documents;

/// <summary>
/// Describes what the preview dialog shows for a document, at any status: it reads the stored bytes,
/// not the document's format, so a document still queued or one whose ingestion failed still
/// previews. A PDF is only identified (the browser draws it from the file); Word becomes blocks;
/// text becomes text cut at the limit. Anything else (PowerPoint, old Office files, other
/// packages, binaries) is <see cref="DocumentErrors.PreviewNotSupported"/>. Returns NotFound for a
/// missing, foreign or other-project document and <see cref="DocumentErrors.FileMissing"/> when the file is gone.
/// </summary>
public sealed class GetDocumentPreviewHandler(
    IRequirementsDocumentRepository documents,
    IDocumentFileStore fileStore,
    DocumentContentInspector inspector,
    IWordPreviewReader wordReader,
    DocumentPreviewLimits limits)
{
    public async Task<Result<DocumentPreviewResponse>> HandleAsync(
        GetDocumentPreviewQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);

        Result<RequirementsDocument> found =
            await documents.FindInProjectAsync(query.ProjectId, query.DocumentId, cancellationToken);
        if (found.IsFailure)
        {
            return Result.Failure<DocumentPreviewResponse>(found.Errors);
        }

        await using Stream? content = fileStore.TryOpenRead(found.Value.Id);
        if (content is null)
        {
            return Result.Failure<DocumentPreviewResponse>(DocumentErrors.FileMissing);
        }

        Result<ContentSignature> inspected = await inspector.InspectAsync(content, cancellationToken);
        if (inspected.IsFailure)
        {
            return Result.Failure<DocumentPreviewResponse>(
                inspected.Errors.Any(error => error.Code == DocumentErrors.LegacyOfficeFile.Code)
                    ? DocumentErrors.PreviewNotSupported
                    : DocumentErrors.PreviewUnreadable);
        }

        content.Position = 0;

        return inspected.Value switch
        {
            ContentSignature.Pdf => Result.Success(Describe(found.Value, DocumentPreviewKinds.Pdf, word: null, text: null)),
            ContentSignature.WordDocument => await ReadWordAsync(found.Value, content, cancellationToken),
            ContentSignature.Text => await ReadTextAsync(found.Value, content, cancellationToken),
            _ => Result.Failure<DocumentPreviewResponse>(DocumentErrors.PreviewNotSupported),
        };
    }

    private async Task<Result<DocumentPreviewResponse>> ReadWordAsync(
        RequirementsDocument document, Stream content, CancellationToken cancellationToken)
    {
        Result<WordPreview> word = await wordReader.ReadAsync(content, cancellationToken);

        return word.IsFailure
            ? Result.Failure<DocumentPreviewResponse>(DocumentErrors.PreviewUnreadable)
            : Result.Success(Describe(document, DocumentPreviewKinds.Word, word.Value.ToResponse(), text: null));
    }

    private async Task<Result<DocumentPreviewResponse>> ReadTextAsync(
        RequirementsDocument document, Stream content, CancellationToken cancellationToken)
    {
        TextPreview text = await TextPreviewReader.ReadAsync(content, limits.MaxTextCharacters, cancellationToken);

        return Result.Success(Describe(
            document, DocumentPreviewKinds.Text, word: null, new TextPreviewResponse(text.Text, text.IsTruncated)));
    }

    private static DocumentPreviewResponse Describe(
        RequirementsDocument document, string kind, WordPreviewResponse? word, TextPreviewResponse? text) =>
        new(document.Id.Value, document.DisplayFileName.Value, kind, word, text);
}
