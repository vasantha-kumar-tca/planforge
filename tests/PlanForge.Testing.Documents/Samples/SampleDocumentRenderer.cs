using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

namespace PlanForge.Testing.Documents.Samples;

/// <summary>
/// Renders a sample requirements source (ADR 0049) as a PDF: A4, Helvetica, one line per source line after word wrap.
/// The committed sample PDFs are its output, and a test renders each source again to prove none has drifted.
/// </summary>
public static class SampleDocumentRenderer
{
    private const double LeftMargin = 50;
    private const double TopLine = 780;

    /// <summary>Reads the source file (a catalogue it names is read from the same folder) and returns the PDF bytes.</summary>
    public static byte[] Render(string sourcePath)
    {
        string fullPath = Path.GetFullPath(sourcePath);
        string directory = Path.GetDirectoryName(fullPath) ?? throw new ArgumentException("The source path has no folder.", nameof(sourcePath));
        IReadOnlyList<IReadOnlyList<SampleLine>> pages = SamplePageLayout.Flow(File.ReadLines(fullPath), directory);

        var builder = new PdfDocumentBuilder();
        PdfDocumentBuilder.AddedFont regular = builder.AddStandard14Font(Standard14Font.Helvetica);
        PdfDocumentBuilder.AddedFont bold = builder.AddStandard14Font(Standard14Font.HelveticaBold);
        foreach (IReadOnlyList<SampleLine> lines in pages)
        {
            Draw(builder.AddPage(PageSize.A4), lines, regular, bold);
        }

        return builder.Build();
    }

    private static void Draw(PdfPageBuilder page, IReadOnlyList<SampleLine> lines, PdfDocumentBuilder.AddedFont regular, PdfDocumentBuilder.AddedFont bold)
    {
        double top = TopLine;
        foreach (SampleLine line in lines)
        {
            if (line.Text.Length > 0)
            {
                page.AddText(line.Text, line.FontSize, new PdfPoint(LeftMargin, top), line.Bold ? bold : regular);
            }

            top -= line.Height;
        }
    }
}
