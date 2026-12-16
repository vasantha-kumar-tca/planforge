using System.Reflection;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

namespace PlanForge.Testing.Documents;

/// <summary>Builds PDF files for tests: text pages, image-only pages, and the two committed encrypted files.</summary>
public static class PdfFixtures
{
    /// <summary>The sentence on the page of both committed encrypted fixtures.</summary>
    public const string EncryptedFixtureText = "This sentence is the readable content of the fixture page.";

    private const double FontSize = 12;
    private const double LeftMargin = 50;
    private const double TopLine = 780;
    private const double LineHeight = 16;

    // A valid 1x1 PNG, enough to make a page that holds an image and no text.
    private static readonly byte[] _onePixelPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==");

    /// <summary>A PDF with one page per argument; a newline in a page's text starts a new line on that page.</summary>
    public static byte[] WithTextPages(params string[] pageTexts)
    {
        var builder = new PdfDocumentBuilder();
        PdfDocumentBuilder.AddedFont font = builder.AddStandard14Font(Standard14Font.Helvetica);

        foreach (string pageText in pageTexts)
        {
            PdfPageBuilder page = builder.AddPage(PageSize.A4);
            string[] lines = pageText.Split('\n');
            for (int index = 0; index < lines.Length; index++)
            {
                page.AddText(lines[index], FontSize, new PdfPoint(LeftMargin, TopLine - (index * LineHeight)), font);
            }
        }

        return builder.Build();
    }

    /// <summary>A PDF with <paramref name="pageCount"/> pages that each hold only an image: what a scan looks like to a text reader.</summary>
    public static byte[] WithImageOnlyPages(int pageCount)
    {
        var builder = new PdfDocumentBuilder();
        for (int index = 0; index < pageCount; index++)
        {
            builder.AddPage(PageSize.A4).AddPng(_onePixelPng, new PdfRectangle(LeftMargin, LeftMargin, 500, 700));
        }

        return builder.Build();
    }

    /// <summary>A one-page PDF that cannot be opened without the password <c>user-secret</c>.</summary>
    public static byte[] EncryptedWithUserPassword() => ReadFixture("encrypted-user-password.pdf");

    /// <summary>A one-page PDF with an owner password only: it opens without a password.</summary>
    public static byte[] EncryptedWithOwnerPasswordOnly() => ReadFixture("owner-password-only.pdf");

    private static byte[] ReadFixture(string fileName)
    {
        Assembly assembly = typeof(PdfFixtures).Assembly;
        string resource = assembly.GetManifestResourceNames().Single(name => name.EndsWith(fileName, StringComparison.Ordinal));
        using Stream stream = assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"The fixture {fileName} is not embedded.");
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);

        return buffer.ToArray();
    }
}
