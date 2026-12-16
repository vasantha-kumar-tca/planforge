using System.IO.Compression;
using System.Xml;
using Microsoft.Extensions.Logging.Abstractions;
using PlanForge.Application.Contracts.Models.Documents;
using PlanForge.Domain.Results;
using PlanForge.Infrastructure.Documents;
using PlanForge.Infrastructure.Tests.TestData;
using PlanForge.Testing.Documents;

namespace PlanForge.Infrastructure.Tests.Documents;

/// <summary>
/// The markup copied out of one paragraph or shape has its own limit
/// (<c>Ingestion:MaxPackageElementCharacters</c>), apart from the limit on a whole part.
/// What it does not bound is described in the <c>PartXml</c> remarks.
/// </summary>
public sealed class PackageElementLimitTests
{
    private const int MaxEntries = 10_000;
    private const long MaxPartBytes = 256 * 1024 * 1024;
    private const string WordMainPart = "word/document.xml";
    private const string FirstSlidePart = "ppt/slides/slide1.xml";

    [Fact]
    public void An_element_of_exactly_the_limit_is_read_and_one_character_more_is_refused()
    {
        string xml = $"<w:p xmlns:w=\"{PartXml.WordprocessingNamespace}\"><w:r><w:t>Hello</w:t></w:r></w:p>";
        int size = MarkupSizeOfFirst(xml, "p");

        PartElement? atLimit = Read(xml, size);
        Action overLimit = () => Read(xml, size - 1);

        atLimit.ShouldNotBeNull().OuterXml.Length.ShouldBe(size);
        overLimit.ShouldThrow<PackageElementTooLargeException>();
    }

    [Fact]
    public async Task A_word_paragraph_at_the_limit_is_read_and_over_it_fails_with_the_element_too_large_reason()
    {
        byte[] docx = WordFixtures.Document([WordFixtures.Body(new string('x', 5_000))]);
        int size = MarkupSizeOfPart(docx, WordMainPart, "p");

        IReadOnlyList<Result<ExtractedPart>> atLimit = await ReadWordAsync(docx, size);
        IReadOnlyList<Result<ExtractedPart>> overLimit = await ReadWordAsync(docx, size - 1);

        ExtractedText.LinesOf(atLimit).ShouldHaveSingleItem().Text.Length.ShouldBe(5_000);
        overLimit[^1].Errors.ShouldHaveSingleItem().Code.ShouldBe("Documents.ElementTooLarge");
    }

    [Fact]
    public async Task A_powerpoint_shape_at_the_limit_is_read_and_over_it_fails_with_the_element_too_large_reason()
    {
        byte[] pptx = PowerPointFixtures.Presentation(new SlideSpec(new string('x', 5_000)));
        int size = MarkupSizeOfPart(pptx, FirstSlidePart, "sp");

        IReadOnlyList<Result<ExtractedPart>> atLimit = await ReadPowerPointAsync(pptx, size);
        IReadOnlyList<Result<ExtractedPart>> overLimit = await ReadPowerPointAsync(pptx, size - 1);

        ExtractedText.LinesOf(atLimit).ShouldHaveSingleItem().Text.Length.ShouldBe(5_000);
        overLimit[^1].Errors.ShouldHaveSingleItem().Code.ShouldBe("Documents.ElementTooLarge");
    }

    private static PartElement? Read(string xml, int maxElementCharacters)
    {
        using XmlReader reader = PartXml.CreateReader(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(xml)));
        return PartXml.ReadNext(reader, (_, localName) => localName == "p", maxElementCharacters);
    }

    private static int MarkupSizeOfFirst(string xml, string localName)
    {
        using XmlReader reader = PartXml.CreateReader(new MemoryStream(System.Text.Encoding.UTF8.GetBytes(xml)));
        return PartXml.ReadNext(reader, (_, name) => name == localName, int.MaxValue).ShouldNotBeNull().OuterXml.Length;
    }

    private static int MarkupSizeOfPart(byte[] package, string partName, string localName)
    {
        using var archive = new ZipArchive(new MemoryStream(package), ZipArchiveMode.Read);
        using Stream part = archive.GetEntry(partName).ShouldNotBeNull().Open();
        using XmlReader reader = PartXml.CreateReader(part);
        return PartXml.ReadNext(reader, (_, name) => name == localName, int.MaxValue).ShouldNotBeNull().OuterXml.Length;
    }

    private static async Task<IReadOnlyList<Result<ExtractedPart>>> ReadWordAsync(byte[] docx, int maxElementCharacters)
    {
        var extractor = new WordDocumentExtractor(
            new PackageLimits(MaxEntries, MaxPartBytes, maxElementCharacters), NullLogger<WordDocumentExtractor>.Instance);
        return await ExtractedText.ReadAsync(extractor, docx, TestContext.Current.CancellationToken);
    }

    private static async Task<IReadOnlyList<Result<ExtractedPart>>> ReadPowerPointAsync(byte[] pptx, int maxElementCharacters)
    {
        var extractor = new PowerPointExtractor(
            new PackageLimits(MaxEntries, MaxPartBytes, maxElementCharacters), NullLogger<PowerPointExtractor>.Instance);
        return await ExtractedText.ReadAsync(extractor, pptx, TestContext.Current.CancellationToken);
    }
}
