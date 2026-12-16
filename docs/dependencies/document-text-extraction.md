# Dependency evaluation: document text extraction

Supports [ADR 0011](../adr/0011-large-document-ingestion-pipeline.md). Evaluated 2026-11-27 with
the `evaluate-dependency` checklist. The packages were added in Day 3b (`feat/pdf-office-extraction`), referenced by Infrastructure only.

All extraction packages are referenced directly only by `PlanForge.Infrastructure`. The agents
library receives text chunks through a port and takes none of them. (The optional deck add-on
may later take ShapeCrawler, which depends on DocumentFormat.OpenXml itself; that is a
transitive reference with its own evaluation, see
[ADR 0011](../adr/0011-large-document-ingestion-pipeline.md).)

## Recommendation

| Format | Package | Verdict |
|---|---|---|
| `.pdf` | PdfPig 0.1.16 | **ADOPT WITH CONDITIONS** |
| `.docx`, `.pptx` | DocumentFormat.OpenXml 3.5.1 | **ADOPT WITH CONDITIONS** |
| `.txt`, `.md` | none (BCL `StreamReader`) | no package needed |

## PDF

```
Package: PdfPig 0.1.16   Verdict: ADOPT WITH CONDITIONS
Need / alternatives: the BCL cannot read PDF text. Alternatives below are rejected.
Licence: Apache-2.0 (https://github.com/UglyToad/PdfPig).
Maintenance: 0.1.16 released 2026-08-22, 0.1.15 in June, 0.1.14 in March; 0.1.17 alphas in
  November 2026; ~49 M downloads; 21 open issues (https://www.nuget.org/packages/PdfPig/).
Compatibility: targets netstandard2.0/2.1, net6.0, net8.0, net9.0; net10.0 is computed
  compatible, no dependencies on modern targets.
Footprint: no transitive packages on net8.0+; pure managed code, no native binaries.
Allowed in: PlanForge.Infrastructure.
Conditions: open from a file path, never a byte array; extract page by page with
  ContentOrderTextExtractor (the README warns against page.Text); detect encrypted and
  image-only PDFs and reject them; run under the job's cancellation token with an overall
  time limit; spike with a 100 MB sample to measure memory before Day 3.
```

Measurement (2026-11-30, Release console harness, one process per file): a 97 MB text-dense PDF
with 30 751 pages peaked at 133 MB of working set and took 67 s; a 100 MB image-heavy PDF peaked
at 59 MB. Both are far below the 1 GiB and 10 minute limits, so no upper size cap was added.
Details: [PDF, Word and PowerPoint extraction plan](../plans/pdf-office-extraction.md#7-risks-and-decisions). The memory spike listed in the conditions above was done in Day 3b, within the thresholds.

Rejected:

- **iText** (AGPL-3.0 or commercial): licence not permissive.
- **Docnet.Core** (MIT, wraps native PDFium): last stable release 2023-09-04, native binaries.
- **PDFsharp** (MIT): built for creating PDFs; text extraction is not a supported feature.
- **Aspose / Syncfusion / IronPDF**: commercial.

## Word and PowerPoint

```
Package: DocumentFormat.OpenXml 3.5.1   Verdict: ADOPT WITH CONDITIONS
Need / alternatives: .docx and .pptx are zipped XML; reading them by hand with
  System.IO.Packaging is possible but long and easy to get wrong.
Licence: MIT (Microsoft, https://www.nuget.org/packages/DocumentFormat.OpenXml/).
Maintenance: 3.5.1 released 2026-03-18; ~500 M downloads; maintained by Microsoft.
Compatibility: the DocumentFormat.OpenXml package itself targets net8.0 and netstandard2.0; the net10.0
  build comes from its dependency DocumentFormat.OpenXml.Framework 3.5.1.
Footprint: DocumentFormat.OpenXml.Framework only.
Allowed in: PlanForge.Infrastructure.
Conditions: open read-only from the stored file; read body text with OpenXmlReader (forward
  only) part by part instead of loading the whole DOM; set OpenSettings.MaxCharactersInPart
  from configuration and reject packages with more ZIP entries than
  Ingestion:MaxPackageEntries (counted with System.IO.Compression first) to stop zip bombs;
  check the main part content type so .xlsx and macro-enabled files are rejected; record slide number or heading path for each chunk.
```

Rejected:

- **ShapeCrawler** (planned for the deck add-on): pulls in Magick.NET, SkiaSharp and native
  assets (https://www.nuget.org/packages/ShapeCrawler/); too heavy for read-only text
  extraction, and the ingestion path should not depend on the optional deck add-on.
- **Microsoft.Extensions.DataIngestion.MarkItDown**: runs MarkItDown as an external process or
  MCP server, so it needs Python; preview packages
  (https://learn.microsoft.com/dotnet/ai/conceptual/data-ingestion).
- **NPOI** (Apache-2.0, not evaluated in depth): its value over the Open XML SDK is legacy
  binary formats, which are out of scope in v1; evaluate it for the converter backlog item.
