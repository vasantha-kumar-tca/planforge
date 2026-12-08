using System.Diagnostics;
using Microsoft.Extensions.Logging;
using ReqMapper.Application.Contracts.Handlers.Documents;
using ReqMapper.Application.Contracts.Models.Documents;
using ReqMapper.Application.Contracts.Repositories.Documents;
using ReqMapper.Application.Contracts.Services.Documents;
using ReqMapper.Application.Helpers.Documents;
using ReqMapper.Application.Helpers.Documents.Chunking;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Services.Documents;

/// <summary>
/// Runs one document through ingestion: <c>Checking</c> (what is the file really), <c>Extracting</c>
/// (read the text and cut it into chunks, saved in batches), <c>Chunking</c> (flush the rest), then
/// <c>Ready</c>. Every status is saved before it is published. A document that cannot be read
/// becomes <c>Failed</c> with a reason for the user; that counts as handled, so the result is a
/// success. A document whose row is gone (deleted while queued) is skipped. Cancellation and
/// unexpected exceptions propagate to the worker, which leaves the status for restart recovery.
/// </summary>
public sealed class ProcessRequirementsDocumentHandler(
    IRequirementsDocumentRepository documents,
    IDocumentFileStore fileStore,
    IDocumentChunkStore chunkStore,
    IIngestionProgressPublisher publisher,
    DocumentContentInspector inspector,
    DocumentExtractorSelector extractors,
    ChunkingSettings chunkingSettings,
    IngestionPolicy policy,
    TimeProvider timeProvider,
    ILogger<ProcessRequirementsDocumentHandler> logger) : IProcessRequirementsDocumentHandler
{
    private const int FirstPercent = 0;

    public async Task<Result> HandleAsync(ProcessRequirementsDocumentCommand command, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);

        RequirementsDocument? document = await documents.FindAsync(command.DocumentId, cancellationToken);
        if (document is null)
        {
            return Result.Success();
        }

        Result<IDocumentTextExtractor> extractor;
        using (Activity? checkingSpan = IngestionTelemetry.StartChecking())
        {
            Result checking = await AdvanceAsync(document, document.BeginChecking(Now), null, cancellationToken);
            if (checking.IsFailure)
            {
                IngestionTelemetry.Fail(checkingSpan, checking.Errors[0]);
                return checking;
            }

            extractor = await ChooseExtractorAsync(document, cancellationToken);
            TagChecked(checkingSpan, extractor);
        }

        if (extractor.IsFailure)
        {
            return await FailAsync(document, extractor.Errors[0], cancellationToken);
        }

        Result extracting = await AdvanceAsync(
            document, document.BeginExtracting(extractor.Value.Format, Now), FirstPercent, cancellationToken);
        if (extracting.IsFailure)
        {
            return extracting;
        }

        await chunkStore.DeleteForDocumentAsync(document.Id, cancellationToken);
        Result<int> chunkCount = await ExtractAndChunkAsync(document, extractor.Value, cancellationToken);
        if (chunkCount.IsFailure)
        {
            await chunkStore.DeleteForDocumentAsync(document.Id, cancellationToken);
            return await FailAsync(document, chunkCount.Errors[0], cancellationToken);
        }

        return chunkCount.Value == 0
            ? await FailAsync(document, DocumentErrors.NoText, cancellationToken)
            : await AdvanceAsync(document, document.Complete(chunkCount.Value, Now), null, cancellationToken);
    }

    private static void TagChecked(Activity? span, Result<IDocumentTextExtractor> extractor)
    {
        if (extractor.IsFailure)
        {
            IngestionTelemetry.Fail(span, extractor.Errors[0]);
            return;
        }

        IngestionTelemetry.TagFormat(span, extractor.Value.Format);
    }

    private DateTimeOffset Now => timeProvider.GetUtcNow();

    private async Task<Result<IDocumentTextExtractor>> ChooseExtractorAsync(
        RequirementsDocument document, CancellationToken cancellationToken)
    {
        await using Stream stream = fileStore.OpenRead(document.Id);
        Result<ContentSignature> signature = await inspector.InspectAsync(stream, cancellationToken);
        if (signature.IsFailure)
        {
            return Result.Failure<IDocumentTextExtractor>(signature.Errors);
        }

        var candidate = new ExtractionCandidate(signature.Value, document.DisplayFileName.Extension, document.Source);

        return extractors.Select(candidate);
    }

    private async Task<Result<int>> ExtractAndChunkAsync(
        RequirementsDocument document, IDocumentTextExtractor extractor, CancellationToken cancellationToken)
    {
        var writer = new ChunkWriter(chunkStore, document, policy.MaxChunksPerDocument);
        var chunker = new StructureAwareChunker(chunkingSettings);

        Result read = await ReadWithSpanAsync(document, extractor, chunker, writer, cancellationToken);
        if (read.IsFailure)
        {
            return Result.Failure<int>(read.Errors);
        }

        using Activity? chunkingSpan = IngestionTelemetry.StartChunking();
        Result chunking = await AdvanceAsync(document, document.BeginChunking(Now), null, cancellationToken);
        Result rest = chunking.IsFailure ? chunking : await AddAsync(writer, chunker.Finish(), document.Id, cancellationToken);
        if (rest.IsFailure)
        {
            IngestionTelemetry.Fail(chunkingSpan, rest.Errors[0]);
            return Result.Failure<int>(rest.Errors);
        }

        await writer.FlushAsync(cancellationToken);
        IngestionTelemetry.TagChunkCount(chunkingSpan, writer.Count);
        return Result.Success(writer.Count);
    }

    private async Task<Result> ReadWithSpanAsync(
        RequirementsDocument document,
        IDocumentTextExtractor extractor,
        StructureAwareChunker chunker,
        ChunkWriter writer,
        CancellationToken cancellationToken)
    {
        using Activity? extractingSpan = IngestionTelemetry.StartExtracting();
        Result read = await ReadPartsAsync(document, extractor, chunker, writer, extractingSpan, cancellationToken);
        if (read.IsFailure)
        {
            IngestionTelemetry.Fail(extractingSpan, read.Errors[0]);
        }

        return read;
    }

    private async Task<Result> ReadPartsAsync(
        RequirementsDocument document,
        IDocumentTextExtractor extractor,
        StructureAwareChunker chunker,
        ChunkWriter writer,
        Activity? extractingSpan,
        CancellationToken cancellationToken)
    {
        await using Stream content = fileStore.OpenRead(document.Id);
        int publishedPercent = FirstPercent;
        int pagesRead = 0;
        int slidesRead = 0;
        int? lastPage = null;
        int? lastSlide = null;

        await foreach (Result<ExtractedPart> result in extractor.ExtractAsync(content, cancellationToken))
        {
            if (result.IsFailure)
            {
                return Result.Failure(result.Errors);
            }

            if (result.Value.PercentComplete is int percent && percent != publishedPercent)
            {
                publishedPercent = percent;
                publisher.Publish(new DocumentProgress(document.Id, document.Status, percent, null, null));
                IngestionTelemetry.RecordProgress(extractingSpan, percent, result.Value.PageNumber);
            }

            pagesRead += CountNew(result.Value.PageNumber, ref lastPage);
            slidesRead += CountNew(result.Value.SlideNumber, ref lastSlide);

            Result added = await AddAsync(writer, chunker.Add(result.Value), document.Id, cancellationToken);
            if (added.IsFailure)
            {
                return added;
            }
        }

        IngestionTelemetry.TagExtracted(extractingSpan, pagesRead, slidesRead, writer.Count);
        return Result.Success();
    }

    /// <summary>One when the part starts a page or slide not seen before; a page that comes in several parts counts once.</summary>
    private static int CountNew(int? number, ref int? last)
    {
        if (number is null || number == last)
        {
            return 0;
        }

        last = number;
        return 1;
    }

    private async Task<Result> AddAsync(
        ChunkWriter writer, IReadOnlyList<ChunkDraft> drafts, DocumentId id, CancellationToken cancellationToken)
    {
        Result added = await writer.AddAsync(drafts, cancellationToken);
        if (writer.ExceededLimit)
        {
            IngestionLog.TooManyChunks(logger, id.Value, policy.MaxChunksPerDocument);
        }

        return added;
    }

    private Task<Result> FailAsync(RequirementsDocument document, ResultError reason, CancellationToken cancellationToken) =>
        AdvanceAsync(document, document.Fail(reason, Now), null, cancellationToken);

    // Save first, then publish: a watcher that reloads the page must never see an older state than the one it was told about.
    private async Task<Result> AdvanceAsync(
        RequirementsDocument document, Result transition, int? percent, CancellationToken cancellationToken)
    {
        if (transition.IsFailure)
        {
            return transition;
        }

        await documents.SaveChangesAsync(cancellationToken);
        publisher.Publish(new DocumentProgress(
            document.Id, document.Status, percent, document.ChunkCount, document.Failure));

        return Result.Success();
    }
}
