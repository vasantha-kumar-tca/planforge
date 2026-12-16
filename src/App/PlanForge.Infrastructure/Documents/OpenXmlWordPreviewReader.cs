using System.Xml;
using DocumentFormat.OpenXml.Packaging;
using DocumentFormat.OpenXml.Wordprocessing;
using Microsoft.Extensions.Logging;
using PlanForge.Application.Contracts.Models.Documents;
using PlanForge.Application.Contracts.Services.Documents;
using PlanForge.Domain.Results;

namespace PlanForge.Infrastructure.Documents;

/// <summary>
/// Reads the body of a <c>.docx</c> into <see cref="WordBlock"/>s in reading order: headings,
/// paragraphs, list items and tables. Images, headers, footers, footnotes and comments are not read,
/// and empty paragraphs are left out. It reads forward-only under the same package limits as
/// <see cref="WordDocumentExtractor"/>, and stops after <see cref="DocumentPreviewLimits.MaxWordBlocks"/> blocks.
/// </summary>
public sealed class OpenXmlWordPreviewReader(
    PackageLimits limits,
    DocumentPreviewLimits previewLimits,
    ILogger<OpenXmlWordPreviewReader> logger) : IWordPreviewReader
{
    private const string ParagraphElement = "p";
    private const string TableElement = "tbl";
    private const int MaxHeadingLevel = 6;
    private const int MaxListLevel = 8;
    private const string CellParagraphSeparator = "\n";

    public Task<Result<WordPreview>> ReadAsync(Stream docx, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(docx);

        var guard = new OpenXmlGuard(logger, nameof(OpenXmlWordPreviewReader), limits);

        return Task.FromResult(guard.Run(() => Read(docx, guard, cancellationToken)));
    }

    private WordPreview Read(Stream docx, OpenXmlGuard guard, CancellationToken cancellationToken)
    {
        using WordprocessingDocument document = WordprocessingDocument.Open(docx, isEditable: false, guard.CreateOpenSettings());
        MainDocumentPart main = document.MainDocumentPart
            ?? throw new InvalidDataException("The Word document has no main part.");

        WordHeadingStyles styles = WordParagraphReader.ReadHeadingStyles(main, guard);
        WordListNumbering numbering = ReadNumbering(main, guard);

        using LimitedReadStream body = guard.Limit(main.GetStream(FileMode.Open, FileAccess.Read));
        using XmlReader reader = PartXml.CreateReader(body);

        List<WordBlock> blocks = [];
        while (PartXml.ReadNext(reader, IsBlock, guard.MaxElementCharacters) is PartElement element)
        {
            cancellationToken.ThrowIfCancellationRequested();

            WordBlock? block = BlockOf(element, styles, numbering);
            if (block is null)
            {
                continue;
            }

            if (blocks.Count == previewLimits.MaxWordBlocks)
            {
                return new WordPreview(blocks, IsTruncated: true);
            }

            blocks.Add(block);
        }

        return new WordPreview(blocks, IsTruncated: false);
    }

    private static WordListNumbering ReadNumbering(MainDocumentPart main, OpenXmlGuard guard)
    {
        NumberingDefinitionsPart? part = main.NumberingDefinitionsPart;
        if (part is null)
        {
            return WordListNumbering.None;
        }

        using LimitedReadStream stream = guard.Limit(part.GetStream(FileMode.Open, FileAccess.Read));
        return WordListNumbering.Read(stream, guard.MaxElementCharacters);
    }

    private static bool IsBlock(string xmlNamespace, string localName) =>
        xmlNamespace == PartXml.WordprocessingNamespace && localName is ParagraphElement or TableElement;

    private static WordBlock? BlockOf(PartElement element, WordHeadingStyles styles, WordListNumbering numbering) =>
        element.LocalName == TableElement
            ? TableBlockOf(new Table(element.OuterXml))
            : ParagraphBlockOf(new Paragraph(element.OuterXml), styles, numbering);

    private static WordBlock? ParagraphBlockOf(Paragraph paragraph, WordHeadingStyles styles, WordListNumbering numbering)
    {
        string text = WordParagraphReader.TextOf(paragraph);
        if (text.Length == 0)
        {
            return null;
        }

        int? headingLevel = WordHeadingStyles.LevelFromOutline(paragraph.ParagraphProperties?.OutlineLevel)
            ?? styles.LevelOf(paragraph.ParagraphProperties?.ParagraphStyleId?.Val?.Value);
        if (headingLevel is int level)
        {
            return new WordBlock(WordBlockKind.Heading, text, Math.Min(level, MaxHeadingLevel), null, null, null);
        }

        NumberingProperties? list = paragraph.ParagraphProperties?.NumberingProperties;
        if (list?.NumberingId?.Val?.Value is int numberId and > 0)
        {
            int listLevel = Math.Clamp(list.NumberingLevelReference?.Val?.Value ?? 0, 0, MaxListLevel);
            return new WordBlock(WordBlockKind.ListItem, text, listLevel, numbering.IsOrdered(numberId, listLevel), null, null);
        }

        return new WordBlock(WordBlockKind.Paragraph, text, null, null, null, null);
    }

    private static WordBlock? TableBlockOf(Table table)
    {
        List<TableRow> tableRows = [.. table.Elements<TableRow>()];
        if (tableRows.Count == 0)
        {
            return null;
        }

        IReadOnlyList<IReadOnlyList<string>> rows = [.. tableRows.Select(row => (IReadOnlyList<string>)[.. row.Elements<TableCell>().Select(TextOfCell)])];
        bool hasHeaderRow = tableRows[0].TableRowProperties?.Elements<TableHeader>().Any() == true;

        return new WordBlock(WordBlockKind.Table, null, null, null, hasHeaderRow, rows);
    }

    private static string TextOfCell(TableCell cell) =>
        string.Join(
            CellParagraphSeparator,
            cell.Descendants<Paragraph>().Select(WordParagraphReader.TextOf).Where(text => text.Length > 0));
}
