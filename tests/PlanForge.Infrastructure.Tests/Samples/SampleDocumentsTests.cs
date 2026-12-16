using PlanForge.Testing.Documents.Samples;
using UglyToad.PdfPig;

namespace PlanForge.Infrastructure.Tests.Samples;

/// <summary>
/// The committed sample PDFs against their sources (ADR 0049): a source edited without regenerating its PDF fails here,
/// and the page numbers the samples README promises are the pages the sentences are really on.
/// </summary>
public sealed class SampleDocumentsTests
{
    private const string HarbourviewMandate = "All services are hosted in the customer's existing Azure tenant and integrate with their Entra ID.";
    private const string NorthmereMandate = "The portal must be built with .NET and Angular, store data in PostgreSQL and run on the council's Azure tenant.";
    private const string LedgerlineGoSentence = "The payment ledger is written in Go.";
    private const int NorthmereMinimumPages = 140;

    private static readonly string _samplesFolder = Path.Combine(FindRepositoryRoot(), "samples", "requirements");

    [Theory]
    [InlineData("harbourview-library-requirements")]
    [InlineData("northmere-citizen-portal-requirements")]
    [InlineData("ledgerline-payments-requirements")]
    public void The_committed_pdf_has_the_pages_and_text_its_source_renders_to(string sample)
    {
        byte[] rendered = SampleDocumentRenderer.Render(Path.Combine(_samplesFolder, "sources", sample + ".md"));

        List<string> committed = PageTexts(File.ReadAllBytes(Path.Combine(_samplesFolder, sample + ".pdf")));

        committed.ShouldBe(PageTexts(rendered), "Run 'dotnet run samples/requirements/generate-samples.cs' and commit the PDFs.");
    }

    [Fact]
    public void The_Harbourview_mandate_is_on_page_2_which_the_readme_names()
    {
        List<string> pages = PageTexts(File.ReadAllBytes(Path.Combine(_samplesFolder, "harbourview-library-requirements.pdf")));

        pages.Count.ShouldBe(3);
        Squash(pages[1]).ShouldContain(Squash(HarbourviewMandate));
        ReadmeText().ShouldContain("page 2");
    }

    [Fact]
    public void The_Northmere_portal_is_about_150_pages_with_its_mandate_on_page_6_which_the_readme_names()
    {
        List<string> pages = PageTexts(File.ReadAllBytes(Path.Combine(_samplesFolder, "northmere-citizen-portal-requirements.pdf")));

        pages.Count.ShouldBeGreaterThanOrEqualTo(NorthmereMinimumPages);
        Squash(pages[5]).ShouldContain(Squash(NorthmereMandate));
        ReadmeText().ShouldContain("page 6");
    }

    [Fact]
    public void The_Ledgerline_spec_names_the_Go_ledger_and_the_Kafka_stream()
    {
        string text = string.Join(' ', PageTexts(File.ReadAllBytes(Path.Combine(_samplesFolder, "ledgerline-payments-requirements.pdf"))).Select(Squash));

        text.ShouldContain(Squash(LedgerlineGoSentence));
        text.ShouldContain("Kafka event stream");
        text.ShouldContain("Angular application");
    }

    private static string ReadmeText() => File.ReadAllText(Path.Combine(_samplesFolder, "README.md"));

    /// <summary>The text of each page with every run of whitespace reduced to one space, so line wrapping does not matter.</summary>
    private static List<string> PageTexts(byte[] pdf)
    {
        using PdfDocument document = PdfDocument.Open(pdf);

        return [.. document.GetPages().Select(page => string.Join(' ', page.GetWords().Select(word => word.Text)))];
    }

    private static string Squash(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    private static string FindRepositoryRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !File.Exists(Path.Combine(folder.FullName, "PlanForge.slnx")))
        {
            folder = folder.Parent;
        }

        return folder?.FullName ?? throw new InvalidOperationException("PlanForge.slnx was not found above the test output folder.");
    }
}
