using System.Runtime.CompilerServices;
using System.Text;
using PlanForge.Application.Contracts.Models.Documents;
using PlanForge.Domain.Documents;
using PlanForge.Domain.Results;

namespace PlanForge.Infrastructure.Documents;

/// <summary>
/// Reads a UTF-8 text file line by line and hands the lines out in parts, so a large file is never
/// held in memory whole. The reader is strict: bytes that are not valid UTF-8 (including a UTF-16
/// byte order mark) end the reading with <see cref="DocumentErrors.NotUtf8Text"/> instead of
/// turning into replacement characters. A UTF-8 byte order mark is skipped. Lines end with LF or
/// CRLF and are numbered from 1.
/// </summary>
internal static class Utf8LineReader
{
    /// <summary>How many lines go into one part. A part is the unit the chunker and the percent report work in.</summary>
    internal const int LinesPerPart = 1_000;

    private const int MaxPercent = 100;

    // The identifier flag makes StreamReader recognise and skip the UTF-8 byte order mark.
    private static readonly UTF8Encoding _strictUtf8 = new(encoderShouldEmitUTF8Identifier: true, throwOnInvalidBytes: true);

    /// <param name="content">The file. Its position tells how far the reading has come when it can seek.</param>
    /// <param name="toLine">Turns a line number and the raw text into the extracted line; this is where a format finds its headings.</param>
    /// <param name="cancellationToken">Stops the reading.</param>
    public static async IAsyncEnumerable<Result<ExtractedPart>> ReadPartsAsync(
        Stream content,
        Func<int, string, ExtractedLine> toLine,
        [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using var reader = new StreamReader(content, _strictUtf8, detectEncodingFromByteOrderMarks: false, leaveOpen: true);
        List<ExtractedLine> lines = [];
        int number = 0;

        while (true)
        {
            (string? text, bool isUtf8) = await ReadLineAsync(reader, cancellationToken);
            if (!isUtf8)
            {
                yield return Result.Failure<ExtractedPart>(DocumentErrors.NotUtf8Text);
                yield break;
            }

            if (text is null)
            {
                break;
            }

            number++;
            lines.Add(toLine(number, text));

            if (lines.Count == LinesPerPart)
            {
                yield return Result.Success(ToPart(lines, content));
                lines = [];
            }
        }

        if (lines.Count > 0)
        {
            yield return Result.Success(ToPart(lines, content));
        }
    }

    // An iterator cannot yield from a catch block, so the invalid-bytes case is reported as a value.
    private static async Task<(string? Text, bool IsUtf8)> ReadLineAsync(StreamReader reader, CancellationToken cancellationToken)
    {
        try
        {
            return (await reader.ReadLineAsync(cancellationToken), true);
        }
        catch (DecoderFallbackException)
        {
            return (null, false);
        }
    }

    private static ExtractedPart ToPart(List<ExtractedLine> lines, Stream content) =>
        new(lines, PageNumber: null, SlideNumber: null, PercentRead(content));

    // Not every stream can tell its length; then the percent is unknown rather than guessed.
    private static int? PercentRead(Stream content)
    {
        if (!content.CanSeek || content.Length == 0)
        {
            return null;
        }

        return (int)Math.Min(MaxPercent, content.Position * MaxPercent / content.Length);
    }
}
