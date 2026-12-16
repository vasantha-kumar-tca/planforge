using System.IO.Compression;
using System.Text;
using System.Xml;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using PlanForge.Application.Contracts.Models.Documents;
using PlanForge.Domain.Results;

namespace PlanForge.Infrastructure.Documents;

/// <summary>
/// Reads the paragraphs of a Word document's main part forward-only, in batches, so a large
/// document is never held in memory whole. It owns the opened document. Paragraphs in tables are
/// read too; empty paragraphs are left out; headers, footers, comments and footnotes are not read.
/// </summary>
internal sealed class WordParagraphReader : IDisposable
{
    private const int MaxPercent = 100;
    private const string ParagraphElement = "p";

    private readonly WordprocessingDocument _document;
    private readonly XmlReader _reader;
    private readonly LimitedReadStream _mainPart;
    private readonly long _declaredMainPartBytes;
    private readonly int _maxElementCharacters;
    private readonly WordHeadingStyles _headingStyles;
    private int _lastLineNumber;

    private WordParagraphReader(
        WordprocessingDocument document,
        XmlReader reader,
        LimitedReadStream mainPart,
        long declaredMainPartBytes,
        int maxElementCharacters,
        WordHeadingStyles headingStyles)
    {
        _document = document;
        _reader = reader;
        _mainPart = mainPart;
        _declaredMainPartBytes = declaredMainPartBytes;
        _maxElementCharacters = maxElementCharacters;
        _headingStyles = headingStyles;
    }

    /// <summary>How much of the main part has been read, 0 to 100, or <see langword="null"/> when its size is unknown.</summary>
    public int? PercentRead =>
        _declaredMainPartBytes > 0
            ? (int)Math.Min(MaxPercent, _mainPart.BytesRead * MaxPercent / _declaredMainPartBytes)
            : null;

    /// <summary>Opens the document and positions the reader at the start of the body.</summary>
    /// <param name="content">A seekable stream over the .docx file.</param>
    /// <param name="guard">Turns the library's bad-file exceptions into a failed result.</param>
    public static Result<WordParagraphReader> Open(Stream content, OpenXmlGuard guard)
    {
        ArgumentNullException.ThrowIfNull(content);
        ArgumentNullException.ThrowIfNull(guard);

        return guard.Run(() => Build(content, guard));
    }

    /// <summary>The next paragraphs as lines, at most one part's worth; empty when the body has been read to its end.</summary>
    public IReadOnlyList<ExtractedLine> ReadBatch()
    {
        List<ExtractedLine> lines = [];

        while (lines.Count < Utf8LineReader.LinesPerPart && PartXml.ReadNext(_reader, IsParagraph, _maxElementCharacters) is PartElement element)
        {
            AddLine(lines, new Paragraph(element.OuterXml));
        }

        return lines;
    }

    public void Dispose()
    {
        _reader.Dispose();
        _mainPart.Dispose();
        _document.Dispose();
    }

    // The sizes come from the ZIP directory, read before Open XML takes over the stream. A missing
    // entry only means there is no percent to show.
    private static WordParagraphReader Build(Stream content, OpenXmlGuard guard)
    {
        Dictionary<string, long> declaredSizes = ReadDeclaredSizes(content);
        content.Position = 0;

        WordprocessingDocument document = WordprocessingDocument.Open(content, isEditable: false, guard.CreateOpenSettings());
        try
        {
            MainDocumentPart main = document.MainDocumentPart
                ?? throw new InvalidDataException("The Word document has no main part.");
            WordHeadingStyles styles = ReadHeadingStyles(main, guard);
            LimitedReadStream body = guard.Limit(main.GetStream(FileMode.Open, FileAccess.Read));
            long declaredBytes = declaredSizes.GetValueOrDefault(main.Uri.OriginalString.TrimStart('/'));
            return new WordParagraphReader(document, PartXml.CreateReader(body), body, declaredBytes, guard.MaxElementCharacters, styles);
        }
        catch
        {
            document.Dispose();
            throw;
        }
    }

    internal static WordHeadingStyles ReadHeadingStyles(MainDocumentPart main, OpenXmlGuard guard)
    {
        StyleDefinitionsPart? stylesPart = main.StyleDefinitionsPart;
        if (stylesPart is null)
        {
            return WordHeadingStyles.None;
        }

        using LimitedReadStream stream = guard.Limit(stylesPart.GetStream(FileMode.Open, FileAccess.Read));
        return WordHeadingStyles.Read(stream, guard.MaxElementCharacters);
    }

    private static Dictionary<string, long> ReadDeclaredSizes(Stream content)
    {
        using var archive = new ZipArchive(content, ZipArchiveMode.Read, leaveOpen: true);
        return archive.Entries.ToDictionary(entry => entry.FullName, entry => entry.Length, StringComparer.OrdinalIgnoreCase);
    }

    private static bool IsParagraph(string xmlNamespace, string localName) =>
        xmlNamespace == PartXml.WordprocessingNamespace && localName == ParagraphElement;

    private void AddLine(List<ExtractedLine> lines, Paragraph paragraph)
    {
        string text = TextOf(paragraph);
        if (text.Length == 0)
        {
            return;
        }

        string? styleId = paragraph.ParagraphProperties?.ParagraphStyleId?.Val?.Value;
        int? level = WordHeadingStyles.LevelFromOutline(paragraph.ParagraphProperties?.OutlineLevel)
            ?? _headingStyles.LevelOf(styleId);

        _lastLineNumber++;
        lines.Add(new ExtractedLine(_lastLineNumber, text, level));
    }

    internal static string TextOf(Paragraph paragraph)
    {
        var text = new StringBuilder();
        foreach (OpenXmlElement element in paragraph.Descendants())
        {
            switch (element)
            {
                case Text run:
                    text.Append(run.Text);
                    break;
                case TabChar:
                    text.Append('\t');
                    break;
            }
        }

        return text.ToString().Trim();
    }
}
