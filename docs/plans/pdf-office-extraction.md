# Plan: PDF, Word and PowerPoint text extraction (Day 3b)

**Gate 1 approved (2026-11-30), status built and reviewed.** Branch `feat/pdf-office-extraction`. An addendum to
[projects-ingestion.md](projects-ingestion.md) (Day 3a): every contract, stage, event and limit
there stays; this plan lists only what is added. Follows
[ADR 0011](../adr/0011-large-document-ingestion-pipeline.md) with no departure, so no new ADR.
Dependency evaluation: §8 (updates [document-text-extraction.md](../dependencies/document-text-extraction.md)).

## 1. Goal

The delivery manager can upload text-based `.pdf`, `.docx` and `.pptx` files as well as text and
Markdown. They move through the same stages to Ready, and their chunks point back at a page, a
heading path or a slide. Files that cannot be read safely or truthfully (old Office formats,
password-protected or scanned PDFs, zip bombs, other ZIP files) fail before any content is parsed
by a third-party reader, with a reason that says what to do. Satisfies AC1 to AC8 of the item.

## 2. Design

**Domain.** `DocumentFormat` gains `Pdf`, `Docx`, `Pptx` (text column of 20, no migration).
`DocumentErrors` gains the codes in §3.2.

**Application** (`Documents/`).
- `ContentSignature` gains `WordDocument` and `PowerPointPresentation`. `ZipPackage` now means
  "any other ZIP" (`.zip`, `.xlsx`, macro-enabled `.docm`/`.pptm`).
- `PackageLimits(int MaxEntries, long MaxPartBytes)`: record built from options, like `ChunkingSettings`.
- `DocumentContentInspector(PackageLimits)`: the `Checking` stage. Reads the first bytes
  (`ContentSniffer`), fails OLE files with `LegacyOfficeFile`, and for a ZIP asks
  `OfficePackageInspector`. Moves `SniffAsync` out of the handler, which stays under 200 lines.
- `OfficePackageInspector` (internal static, BCL only): (1) reads the ZIP end-of-central-directory
  record itself and compares its entry count with `MaxEntries`; (2) only then opens
  `System.IO.Compression.ZipArchive` and checks every entry's declared uncompressed size against
  `MaxPartBytes`; (3) reads `[Content_Types].xml` (`XmlReader`, DTDs prohibited, through
  `LimitedReadStream`) and returns `WordDocument` or `PowerPointPresentation` when an `Override`
  has the exact main content type, else `ZipPackage`. Step 1 is ours because
  `ZipArchive.Entries` materialises every entry: a 100 MB central directory holds about two
  million entries, hundreds of MB of objects, before we could count them. ADR 0011's rule
  ("counted from the central directory before Open XML opens the file") holds.
- `LimitedReadStream` gains a public `long BytesRead` (for the DOCX percent).
- `ProcessRequirementsDocumentHandler`: `ChooseExtractorAsync` calls the inspector; an inspector
  failure goes to `FailAsync` like a selector failure. Nothing else changes.

**Infrastructure** (`Documents/`). Three new Strategy implementations of `IDocumentTextExtractor`,
registered after the 3a ones in this order, so `UnsupportedType` lists
`.txt, .md, .markdown, .pdf, .docx or .pptx`. Each `CanExtract` looks at the signature only, so
content decides (AC7): a PDF named `.txt` is read as PDF, a `.docx` named `.pptx` as Word.
- `PdfTextExtractor` (`Format` Pdf, `.pdf`, signature `Pdf`): `PdfDocument.Open(stream)`
  (seekable `FileStream`, never a byte array); per page `ContentOrderTextExtractor.GetText(page)`,
  split into lines; one `ExtractedPart` per page with `PageNumber`; no headings. Checks the
  cancellation token between pages.
- `WordDocumentExtractor` (`Docx`, `.docx`, `WordDocument`): opens read-only with
  `OpenSettings.MaxCharactersInPart = MaxPartBytes`; builds a style map (`WordHeadingStyles`:
  style ID to level from `w:outlineLvl` or the built-in style name `heading N`, which is not
  localised, unlike the ID); reads the main part forward-only with `OpenXmlReader.Create(Stream)`
  over a `LimitedReadStream(partStream, MaxPartBytes)`. One `ExtractedLine` per paragraph (`w:t`
  joined, `w:tab` as tab), table-cell paragraphs included, `HeadingLevel` from the style map or a
  direct `w:outlineLvl`. Parts of 1 000 paragraphs, no page or slide. Headers, footers, comments
  and footnotes are not read.
- `PowerPointExtractor` (`Pptx`, `.pptx`, `PowerPointPresentation`): slides in `SlideIdList`
  order (hidden slides included); each slide part read with `OpenXmlReader` (cap via
  `OpenSettings`); one line per DrawingML paragraph; text of a `title`/`ctrTitle` placeholder gets
  `HeadingLevel` 1, so the heading path is the slide title. One part per slide with
  `SlideNumber`. Speaker notes, charts and SmartArt are not read (D4).
- Line numbers run on across the whole document (not per page), so a chunk's
  `StartLine`/`EndLine` stay exact when the chunker merges small pages.
- `IngestionOptions`, validator, `appsettings.json`: keys in §3.3; DI registers `PackageLimits`.
- Third-party exceptions are caught specifically and turned into the codes in §3.2, using a
  value return as in `Utf8LineReader` (an iterator cannot yield in `catch`); a Warning log
  carries the exception type. Anything else still ends as `ProcessingError` via the worker.

**Api.** No change: `GET /rules` already returns every extractor's extensions.

**Web.** No behaviour change, confirmed: the drop zone's `accept` and the hint come from
`acceptedFileExtensions`, failures render `failure.message` verbatim, and `format` is not shown.
Only the type `format: 'PlainText' | 'Markdown' | null` in `models/document.model.ts` must add
`'Pdf' | 'Docx' | 'Pptx'` so the model still mirrors the DTO.

Patterns: Strategy (extractors, unchanged selector).

## 3. Contracts

### 3.1 Signatures

```csharp
public sealed record PackageLimits(int MaxEntries, long MaxPartBytes);           // Application
public sealed class DocumentContentInspector(PackageLimits limits) {
    public Task<Result<ContentSignature>> InspectAsync(Stream content, CancellationToken cancellationToken); }
public enum ContentSignature { Text, Pdf, ZipPackage, WordDocument, PowerPointPresentation, OleCompound, NotUtf8Text, Binary }
public enum DocumentFormat { PlainText, Markdown, Pdf, Docx, Pptx }               // Domain
```

No endpoint or DTO change; `DocumentResponse.Format` can now carry the three new names.

### 3.2 New stored failures (all `ErrorType.Failure`, shown as the row's reason)

| Code | Raised by | Message |
|---|---|---|
| `Documents.LegacyOfficeFile` | inspector, OLE signature | `This is an older Word or PowerPoint file (.doc, .ppt) or a password-protected Office file, and it cannot be read. Open it in Word or PowerPoint, save it as .docx or .pptx without a password, and upload it again.` |
| `Documents.EncryptedPdf` | PDF extractor | `This PDF is password-protected, so its text cannot be read. Save a copy without a password and upload that.` |
| `Documents.ScannedPdf` | PDF extractor, after the last page | `This PDF has almost no selectable text; it looks like a scanned image. Upload a PDF with selectable text, or paste the text instead.` |
| `Documents.PackageLimitExceeded(maxEntries, maxPartBytes)` | inspector; DOCX reader over the cap | `This file has more than 10000 internal parts or a part larger than 256 MB when unpacked, so it was not opened. Split it into smaller documents.` |
| `Documents.ElementTooLarge` | Word and PowerPoint extractors (`OpenXmlGuard`), one paragraph or shape over `MaxPackageElementCharacters` | `One paragraph or shape in this file is too large to read. Split it into smaller paragraphs or slides and upload it again.` |
| `Documents.DamagedFile` | inspector, all three extractors | `The file could not be read; it may be damaged. Open it, save a new copy and upload that.` |
| `Documents.PdfTooLarge(maxPdfBytes)` | PDF extractor, **only if step 2 needs the fallback** | `PDF files can be at most {n} MB. Split the PDF into smaller files, or paste the text instead.` |

`UnsupportedType` (plain ZIP, `.xlsx`, `.docm`, binary) is unchanged in code; its text now lists
six extensions. Password-protected `.docx`/`.pptx` files are stored as OLE containers, hence the
wording of `LegacyOfficeFile`. `DamagedFile` is beyond the ACs but stops corrupt files reading
as "failed unexpectedly".

**Encrypted PDF:** PdfPig throws `PdfDocumentEncryptedException` when it cannot open a PDF with
the empty user password. PDFs encrypted only with an owner password (print or copy restrictions)
open and are read (D2).
**Scanned PDF:** count non-whitespace characters per page; after the last page, if the average
is below `MinPdfCharactersPerPage` (40), fail. A real text page has about 1 500 to 3 000; a
scanned page with an OCR'd page number or footer has under 30. A zero-page PDF ends as `NoText`.

### 3.3 Configuration (`Ingestion`, validated on start)

| Key | Default | Rule and reason |
|---|---|---|
| `MaxPackageEntries` | 10000 | 1 to 65534 (a ZIP64 count marker then always fails). A 500-slide deck has about 3 000. |
| `MaxPackagePartBytes` | 268435456 (256 MB) | > 0. 500 chunks of 48 000 characters are 24 M characters, which WordprocessingML markup can blow up 5 to 10 times. |
| `MaxPackageElementCharacters` | 4000000 | > 0. Most characters of markup one paragraph or shape may have, because it is read whole into memory; over it the file fails with `Documents.ElementTooLarge`. |
| `MinPdfCharactersPerPage` | 40 | >= 1. Average non-whitespace characters per page below which a PDF counts as scanned. |
| `MaxPdfBytes` | not added | Only added by the fallback in step 2; then <= `MaxFileBytes`. |

ADR 0011's "cap on extracted characters" is the existing chunk cap
(`MaxChunksPerDocument` x `ChunkCharacterBudget`, reading stops at chunk 501) plus
`MaxPackagePartBytes` per Office part; a third key would state the same limit twice (D3).

### 3.4 Percent while `Extracting`

| Format | Percent |
|---|---|
| PDF | page n of `NumberOfPages` |
| DOCX | `BytesRead` of the main part's `LimitedReadStream` / its declared uncompressed size from `ZipArchive` (capped at 100) |
| PPTX | slide n of the slide count |

## 4. Flow

**Main (AC1).** Worker > handler: `Checking` > inspector sees `%PDF-` > selector picks
`PdfTextExtractor` > `Extracting` 0 % > one part per page, percent published when it changes >
`Chunking` > `Ready` with chunks located by page.
**Failure (AC6).** `.docx` upload with 50 000 entries: `Checking` > the end-of-central-directory
count exceeds 10 000 > `Failed PackageLimitExceeded`; `ZipArchive` and Open XML never open it, no
`Extracting` event.

## 5. Tests

Fixture files are generated in the tests: PDFs with PdfPig's `PdfDocumentBuilder` (scanned = a
page with only an image), Office files with the Open XML SDK, ZIPs with `ZipArchive`, OLE as the
signature plus bytes. Two committed encrypted PDF fixtures, made with pypdf, are documented in
`tests/ReqMapper.Testing.Documents/Fixtures/README.md`. Test projects may reference both packages.

| AC | Tests |
|---|---|
| 1 | Infrastructure: PDF parts per page, page numbers, rising percent, line numbers run on. Api: 3-page PDF reaches `Ready` over SSE, stages in order, percent rises, chunks have `PageNumber`. |
| 2 | `WordHeadingStyles` (outline level, `heading 2` name with a localised ID); DOCX extractor headings, table text, percent. Api: DOCX with H1/H2 reaches `Ready`, heading paths `A > B`. |
| 3 | PPTX extractor: slide order from `SlideIdList`, title as heading, slide numbers. Api: `Ready`, chunks have `SlideNumber`. |
| 4 | Inspector: OLE gives `LegacyOfficeFile`. Api: `.doc` and `.ppt` `Failed` with that message. |
| 5 | PDF extractor: encrypted fixture gives `EncryptedPdf`; image-only PDF gives `ScannedPdf`; owner-password-only PDF reads (if D2 holds). Api: both `Failed`, chunks deleted. |
| 6 | `OfficePackageInspector`: count over the cap read from the record alone (a stream that throws if read past the record proves `ZipArchive` was not used), ZIP64 marker, declared part over cap, truncated ZIP gives `DamagedFile`, `.xlsx` and plain ZIP give `ZipPackage`, `.docm` gives `ZipPackage`. DOCX reader over cap with a lying header. Api with small caps: `Failed` straight after `Checking`. |
| 7 | Selector/extractor `CanExtract` per signature; Api: PDF named `.txt`, DOCX named `.pptx` read by content. |
| 8 | Domain: `UnsupportedType` with six extensions, new messages with configured numbers. `GetProjectRules` lists six. Architecture: `DependencyRuleTests` gains `PdfPig`, `DocumentFormat.OpenXml` (and `.Framework`): only Infrastructure among `src/` projects references them, no other assembly uses `UglyToad.PdfPig*` or `DocumentFormat.OpenXml*` types. |

Also: options validator (each new key, entries above 65534); damaged PDF and DOCX give
`DamagedFile`; cancellation between pages.

## 6. Work breakdown

1. **backend-dev** · `add-domain-model`: `DocumentFormat` values, `DocumentErrors` codes; Domain tests.
2. **backend-dev** · `add-use-case` (spike, not committed): **PdfPig memory measurement**, after
   `PdfTextExtractor` builds (step 4) or with a 20-line harness. In the scratchpad, generate with
   `PdfDocumentBuilder` (a) about 100 MB of image-heavy pages, each with a paragraph and a
   ~250 KB JPEG, (b) a text-dense PDF of about 100 MB, and 25 and 50 MB versions of both. Run the
   extraction loop in a Release console harness (enumerate every part, discard it) and once
   through the API with (a), reading `Process.PeakWorkingSet64` and `dotnet-counters` (working
   set, GC heap). Report size, pages, peak working set, peak GC heap and duration.
   **Threshold: peak working set at or below 1 GiB and extraction within 10 minutes for a 100 MB
   PDF.** Over it, the fallback: add `Ingestion:MaxPdfBytes` set to the largest measured size
   under the threshold (rounded down to 5 MB), checked first in `PdfTextExtractor` against the
   stream length, failing `Documents.PdfTooLarge`, with its tests. The numbers go into §7.
3. **backend-dev** · `add-use-case`: `ContentSignature`, `PackageLimits`, `OfficePackageInspector`,
   `DocumentContentInspector`, `LimitedReadStream.BytesRead`, handler change; Application tests.
4. **backend-dev** · `add-persistence`: packages pinned in `Directory.Packages.props`,
   references in Infrastructure; three extractors, `WordHeadingStyles`, options keys, validator,
   DI order; Infrastructure, Api and architecture tests (§5).
5. **frontend-dev** · `add-angular-feature`: `format` union in `document.model.ts`; `npm run lint`,
   `test:ci`, `build`.
6. **code-reviewer** · `review-checklist`, `security-review`: zip-bomb and XML (DTD) handling,
   exception mapping, no third-party types outside Infrastructure.
7. **docs-sync** · `update-codebase-tour`, `update-adr-index`: tour entries for the inspector and
   extractors; `docs/architecture.md` ingestion formats; the measurement result and §8 in
   `docs/dependencies/document-text-extraction.md` (it wrongly says Open XML itself has a net10.0
   build; its Framework dependency has).
8. **devex-engineer** · `author-agent-workflow`: a "PdfPig, DocumentFormat.OpenXml: only
   Infrastructure" row in `.claude/rules/architecture.md` third-party placement.

## 7. Risks and decisions

Risks: PdfPig is synchronous, so a pathological page cannot be interrupted mid-page; the token is
checked between pages and the single worker waits (no time limit, which would leave a runaway
thread). A chunk merged from several small pages records its first page only (one
`PageNumber` in `SourceLocation`); line ranges stay exact. A scanned PDF is read to the end before
failing. PDF headings are not detected (no font-size guessing).

Decisions for the user:
- **D1** Thresholds: 1 GiB / 10 minutes for 100 MB, and the fallback in step 2.
- **D2** Owner-password-only PDFs are read; only PDFs that need a password to open fail.
- **D3** No separate extracted-characters key (§3.3).
- **D4** Speaker notes, headers, footers, comments are not read in 3b.
- **D5** `MinPdfCharactersPerPage` 40 as an average over all pages (mixed scanned/text PDFs may pass).

**Measurement result** (2026-11-30, Release console harness over `PdfTextExtractor`, a fresh process per file, Windows, workstation GC; images are ~240 KB noise JPEGs, one per page with a short paragraph; text pages hold 62 lines of 14 words):

| Kind | Size | Pages | Peak working set | Peak GC heap | Duration |
|---|---|---|---|---|---|
| image-heavy | 25.1 MB | 110 | 58 MB | 13 MB | 0.6 s |
| image-heavy | 50.2 MB | 220 | 56 MB | 13 MB | 0.9 s |
| image-heavy | 100.3 MB | 439 | 59 MB | 15 MB | 1.1 s |
| text-dense | 24.3 MB | 7 688 | 85 MB | 35 MB | 19.9 s |
| text-dense | 48.6 MB | 15 376 | 98 MB | 48 MB | 33.8 s |
| text-dense | 97.1 MB | 30 751 | 133 MB | 77 MB | 66.6 s |

API run (Release host, a 99.9 MB image-heavy PDF, 417 pages, uploaded with curl): Ready in 5 s including the upload, 4 chunks, host peak working set 137 MB (the peak GC heap of a running host is not observable without extra tooling).

Verdict: the worst case (97 MB text-dense) is 133 MB and 67 s, far below the D1 threshold (1 GiB, 10 min). Memory grows with page count, not file size, and stays flat for image data (PdfPig reads images lazily). The `Ingestion:MaxPdfBytes` fallback is **not** added.

## 8. Dependency evaluation (2026-11-30)

```
Package: PdfPig 0.1.16 (namespace UglyToad.PdfPig)   Verdict: ADOPT WITH CONDITIONS
Need / alternatives: the BCL cannot read PDF; iText AGPL, Docnet native/stale, PDFsharp no extraction.
Licence: Apache-2.0.
Maintenance: 0.1.16 stable 2026-08-22, 0.1.17 alphas through 2026-11-29; 50.4 M downloads.
Compatibility: targets net6.0/netstandard2.0; net10.0 computed compatible; no conflicts.
Footprint: no transitive packages on net6.0+; managed only.
Allowed in: ReqMapper.Infrastructure (and its test projects for fixtures).
Conditions: stable only, no alpha; seekable stream; ContentOrderTextExtractor per page;
  step 2 measurement.

Package: DocumentFormat.OpenXml 3.5.1   Verdict: ADOPT WITH CONDITIONS
Need / alternatives: reading WordprocessingML/PresentationML by hand is long and error-prone;
  ShapeCrawler too heavy, MarkItDown needs Python.
Licence: MIT (Microsoft).
Maintenance: 3.5.1 2026-03-18, 3.4.1 2026-01-06, about 3 releases a year; 503 M downloads.
Compatibility: package targets net8.0/netstandard2.0 (net10.0 computed); its dependency
  DocumentFormat.OpenXml.Framework 3.5.1 has a net10.0 build.
Footprint: DocumentFormat.OpenXml.Framework, System.IO.Packaging 10.0.2 (Microsoft).
Allowed in: ReqMapper.Infrastructure (and its test projects).
Conditions: read-only; forward-only readers; MaxCharactersInPart; inspector runs first.
```
