using System.Globalization;
using ReqMapper.Domain.Results;

namespace ReqMapper.Domain.Documents;

/// <summary>
/// Every named failure of requirements documents. Some are returned to the caller (not found,
/// empty, too large, wrong status); the rest are stored on the document as its
/// <see cref="DocumentFailure"/> when ingestion fails. Numbers come from the caller, so a message
/// always matches the configured limit.
/// </summary>
public static class DocumentErrors
{
    public const string ContentProperty = "Content";

    private const long BytesPerMegabyte = 1_048_576;

    public static ResultError DocumentNotFound { get; } = new(
        "Documents.DocumentNotFound", "This document no longer exists.", ErrorType.NotFound);

    public static ResultError Empty { get; } = new(
        "Documents.Empty", "The document is empty.", ErrorType.Validation, ContentProperty);

    public static ResultError NotUtf8Text { get; } = new(
        "Documents.NotUtf8Text",
        "The file is not UTF-8 text. Save it as UTF-8 and upload it again.",
        ErrorType.Failure);

    public static ResultError NoText { get; } = new(
        "Documents.NoText", "The document contains no text.", ErrorType.Failure);

    public static ResultError ProcessingError { get; } = new(
        "Documents.ProcessingError",
        "Processing failed unexpectedly. Upload the document again.",
        ErrorType.Failure);

    public static ResultError TooLarge(long maxFileBytes) => new(
        "Documents.TooLarge",
        $"The file is larger than the {FormatMegabytes(maxFileBytes)} MB limit. Split it into smaller documents.",
        ErrorType.TooLarge);

    /// <param name="acceptedExtensions">Every extension an extractor accepts, such as <c>.txt</c>.</param>
    public static ResultError UnsupportedType(IReadOnlyList<string> acceptedExtensions)
    {
        ArgumentNullException.ThrowIfNull(acceptedExtensions);

        string extensions = JoinAsNaturalList(acceptedExtensions);

        return new ResultError(
            "Documents.UnsupportedType",
            $"This file type is not supported. Accepted types: {extensions}. "
                + $"Paste the text instead, or save it as {extensions}.",
            ErrorType.Failure);
    }

    public static ResultError TooManyChunks(int maxChunksPerDocument) => new(
        "Documents.TooManyChunks",
        $"This document needs more than {maxChunksPerDocument} chunks; the limit is {maxChunksPerDocument}. "
            + "Split the document into smaller documents.",
        ErrorType.Failure);

    public static ResultError ProcessingInterrupted(int attempts) => new(
        "Documents.ProcessingInterrupted",
        $"Processing was interrupted {attempts} times. Upload the document again.",
        ErrorType.Failure);

    /// <summary>A status change the status machine does not allow.</summary>
    public static ResultError InvalidStatusChange(DocumentStatus from, DocumentStatus to) => new(
        "Documents.InvalidStatusChange",
        $"A document that is {from} cannot become {to}.",
        ErrorType.Conflict);

    // ".txt", ".txt or .md", ".txt, .md or .markdown".
    private static string JoinAsNaturalList(IReadOnlyList<string> items) => items.Count switch
    {
        0 => string.Empty,
        1 => items[0],
        _ => $"{string.Join(", ", items.Take(items.Count - 1))} or {items[^1]}",
    };

    // "0.##" prints 100 for exactly 100 MB and 0.5 for half a megabyte.
    private static string FormatMegabytes(long bytes) =>
        ((decimal)bytes / BytesPerMegabyte).ToString("0.##", CultureInfo.InvariantCulture);
}
