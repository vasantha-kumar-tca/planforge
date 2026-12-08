using System.Diagnostics;
using ReqMapper.Domain.Documents;
using ReqMapper.Domain.Results;

namespace ReqMapper.Application.Helpers.Documents;

/// <summary>
/// The spans of one document's ingestion. They carry the document format, page, slide and chunk counts and an error code,
/// never a line of the document or a file name. The host opts in by listening to <see cref="SourceName"/>; with no
/// listener every method does nothing.
/// </summary>
internal static class IngestionTelemetry
{
    public const string SourceName = "ReqMapper.Ingestion";

    private static readonly ActivitySource _source = new(SourceName);

    public static Activity? StartChecking() => _source.StartActivity("reqmapper.ingestion.checking");

    public static Activity? StartExtracting() => _source.StartActivity("reqmapper.ingestion.extracting");

    public static Activity? StartChunking() => _source.StartActivity("reqmapper.ingestion.chunking");

    public static void TagFormat(Activity? span, DocumentFormat format) => span?.SetTag("reqmapper.document.format", format.ToString());

    public static void TagChunkCount(Activity? span, int chunkCount) => span?.SetTag("reqmapper.document.chunk_count", chunkCount);

    public static void TagExtracted(Activity? span, int pagesRead, int slidesRead, int chunkCount)
    {
        span?.SetTag("reqmapper.document.pages_read", pagesRead);
        span?.SetTag("reqmapper.document.slides_read", slidesRead);
        TagChunkCount(span, chunkCount);
    }

    /// <summary>Adds the <c>progress</c> event each time a new percent is published.</summary>
    public static void RecordProgress(Activity? span, int percent, int? page) =>
        span?.AddEvent(new ActivityEvent(
            "progress",
            tags: new ActivityTagsCollection { ["percent"] = percent, ["page"] = page }));

    /// <summary>Marks the span as failed with the error code only; the message can quote the document.</summary>
    public static void Fail(Activity? span, ResultError error) => span?.SetStatus(ActivityStatusCode.Error, error.Code);
}
