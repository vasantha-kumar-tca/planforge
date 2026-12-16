// Regenerates the sample requirements PDFs from the sources in sources/ (ADR 0049).
// Run from anywhere:  dotnet run samples/requirements/generate-samples.cs
// The rendering lives in SampleDocumentRenderer; this file only loops over the sources.
#:project ../../tests/PlanForge.Testing.Documents/PlanForge.Testing.Documents.csproj

using PlanForge.Testing.Documents.Samples;

string samplesFolder = AppContext.GetData("EntryPointFileDirectoryPath") as string
    ?? throw new InvalidOperationException("Run this file with 'dotnet run generate-samples.cs'.");
foreach (string source in Directory.EnumerateFiles(Path.Combine(samplesFolder, "sources"), "*.md"))
{
    string pdfPath = Path.Combine(samplesFolder, Path.GetFileNameWithoutExtension(source) + ".pdf");
    File.WriteAllBytes(pdfPath, SampleDocumentRenderer.Render(source));
    Console.WriteLine($"Wrote {pdfPath}");
}
