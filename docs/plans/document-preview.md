# Plan: Preview uploaded requirements documents

Status: approved at gate 1 on 2026-12-15, revised once (this version).

## 1. Goal

A delivery manager opens an uploaded or pasted requirements document inside PlanForge (PDF,
Word, plain text or Markdown), from the Requirements step or the Blueprint step, reads it,
downloads the original if they want it, closes it and is back where they were. The file is
served only to its own project and never runs as a web page. Roadmap: FR-10 Blueprint review.
Satisfies AC1-AC6. Out of scope: evidence jumps and highlights (kept possible, §8), editing,
`.pptx` and legacy `.doc` preview (they can still be downloaded).

Decisions from gate 1:
- A modal dialog now. A side panel could come later; `DocumentPreviewStore` does not change.
- Download is always offered in the dialog, for every document.
- Pasted text, `.txt` and `.md` preview as plain text. Markdown is shown as its source, never
  rendered, so no untrusted HTML reaches the DOM.

## 2. Design

Rationale: [ADR 0063](../adr/0063-owner-checked-document-file-endpoint-and-word-preview-blocks.md),
[ADR 0064](../adr/0064-pdf-preview-with-pdfjs.md). A modal on the frame, not a route, keeps the
Blueprint page and its page-scoped stores alive (AC3).

- **Domain**: `DocumentErrors` gains `FileMissing` (NotFound, "The original file is no longer
  stored."), `PreviewNotSupported` (Unprocessable, "Only PDF, Word and text files can be
  previewed. You can download the original."), `PreviewUnreadable` (Unprocessable, "This Word
  file could not be read for preview.").
- **Application.Contracts**: `IDocumentFileStore.TryOpenRead`; port `IWordPreviewReader`.
- **Application**: `OpenDocumentFileHandler`; `GetDocumentPreviewHandler`;
  `Helpers/Documents/TextPreviewReader`. Both handlers do owner check then sniff with the
  existing `DocumentContentInspector`, so preview works at any `Status` (AC4): it reads bytes,
  not the nullable `Format`.
- **Infrastructure**: `LocalDocumentFileStore.TryOpenRead`; `OpenXmlWordPreviewReader` reads body
  paragraphs and tables in order, reusing `OpenXmlGuard`, `PartXml.ReadNext` and
  `WordHeadingStyles`; options `DocumentPreviewOptions { MaxWordBlocks = 5000,
  MaxTextCharacters = 200000 }` (`ValidateOnStart`, both > 0).
- **Api**: two endpoints in `DocumentEndpoints`; the deck's `ContentDisposition` builder moves
  to a shared `Api/Http/AttachmentHeaders` (second use) with the security headers.
- **Agents**: none.
- **src/web**: `pdfjs-dist`; dumb components `rm-document-preview-dialog`, `rm-pdf-pages`,
  `rm-word-preview`, `rm-text-preview`; `DocumentPreviewStore` provided at the project frame
  page so both steps share one dialog.

Text: pasted text is written through the same `IDocumentFileStore` as an upload (source
`Pasted`, name "Pasted text"), so every document has one stored file. Text preview: sniffer
reports `ContentSignature.Text`, then `TextPreviewReader` decodes (UTF-8, BOM detected) into a
buffer of `MaxTextCharacters + 1`; if the extra character arrives, the text is cut at the cap
(not inside a surrogate pair) and `isTruncated` is true. Other sniffed text (HTML saved as
`.txt`) is shown as plain text, which is safe.

## 3. Contracts

```csharp
// Contracts/Services/Documents/IDocumentFileStore.cs (added member)
Stream? TryOpenRead(DocumentId id); // null if file or folder is missing; other IO errors throw

// Contracts/Services/Documents/IWordPreviewReader.cs
Task<Result<WordPreview>> ReadAsync(Stream docx, CancellationToken ct);
// Contracts/Models/Documents
record WordPreview(IReadOnlyList<WordBlock> Blocks, bool IsTruncated);
record WordBlock(WordBlockKind Kind, string? Text, int? Level, bool? Ordered,
                 bool? HasHeaderRow, IReadOnlyList<IReadOnlyList<string>>? Rows);
enum WordBlockKind { Heading, Paragraph, ListItem, Table }
```

Application: `OpenDocumentFileQuery(Guid ProjectId, Guid DocumentId)` →
`Result<DocumentFile>`, `DocumentFile(Stream Content, string ContentType, string FileName)`;
`GetDocumentPreviewQuery` (same ids) → `Result<DocumentPreviewResponse>`.
`TextPreviewReader.ReadAsync(Stream, int maxCharacters, ct)` → `TextPreview(string Text,
bool IsTruncated)`.

DTOs (JSON camelCase):
- `DocumentPreviewResponse { documentId: Guid, fileName: string, kind: "Pdf"|"Word"|"Text",
  word: WordPreviewResponse?, text: TextPreviewResponse? }`. `word` only for Word, `text` only
  for Text.
- `WordPreviewResponse { blocks: WordBlockResponse[], isTruncated: bool }`.
- `WordBlockResponse { kind, text?, level?, ordered?, hasHeaderRow?, rows?: string[][] }`.
  Heading: `text`, `level` 1-6. ListItem: `text`, `level` (nesting 0-8), `ordered`.
  Paragraph: `text`. Table: `rows` (cell text), `hasHeaderRow` (`w:tblHeader`).
- `TextPreviewResponse { text: string, isTruncated: bool }`.

Endpoints (group `/api/projects/{projectId}/documents`):
- `GET /{documentId}/file` → 200 stream; 404 `Documents.DocumentNotFound` (also another
  owner's or project's id), 404 `Documents.FileMissing`. Content-Type from sniffing: Pdf →
  `application/pdf`, Word → `application/vnd.openxmlformats-officedocument.wordprocessingml.document`,
  PowerPoint → `...presentationml.presentation`, all else (including text) `application/octet-stream`.
  Headers: `X-Content-Type-Options: nosniff`, `Content-Disposition: attachment; filename=..;
  filename*=UTF-8''..`, `Content-Security-Policy: default-src 'none'; sandbox`,
  `Cache-Control: no-store`, `Cross-Origin-Resource-Policy: same-origin`. The file name is the
  document's `FileName`; for a pasted document the handler appends `.txt` ("Pasted text.txt").
- `GET /{documentId}/preview` → 200 `DocumentPreviewResponse`; 404 as above; 422
  `Documents.PreviewNotSupported` (pptx, legacy OLE, other zip, binary), 422
  `Documents.PreviewUnreadable` (damaged docx, package limits exceeded).

Angular (`models/document-preview.model.ts`) mirrors the DTOs: `DocumentPreview`,
`WordPreview`, `WordBlock`, `TextPreview`. `ProjectsApiService`
(`data-access/projects-api.service.ts`) adds `getDocumentPreview(projectId, documentId)` and
`getDocumentFile(projectId, documentId): Observable<HttpResponse<Blob>>` (`observe: 'response'`,
`responseType: 'blob'`). `DocumentRow` adds `canPreview: boolean`: true when `documentId` exists.
It ignores `format`: the server decides, and a `.pptx` row still opens the dialog so the user
can download it.

Values shown: `fileName`, `kind`, `word.blocks[*]`, `word.isTruncated`, `text.text`,
`text.isTruncated`; page count and page numbers come from the PDF through pdf.js (the only
screen values not in a DTO).

## 4. Flow

Main (PDF from Blueprint):
1. User picks a file in "View documents"; page calls `DocumentPreviewStore.open(projectId,
   {id, fileName})`; dialog opens in `loading`.
2. Store calls `GET .../preview`; Api → handler → `FindInProjectAsync` → `TryOpenRead` →
   `InspectAsync` → `kind: Pdf`.
3. Store state `pdf`; `rm-pdf-pages` lazily imports pdf.js, store fetches `GET .../file`
   (`Blob`, then `arrayBuffer()`), pages render as they scroll in.
4. Close (button, Escape): `close()` cancels requests; focus returns to the menu trigger; the
   blueprint, its open choice dialog state and scroll are untouched.

Text: step 2 returns `kind: Text` with `text`; state `text`; `rm-text-preview` shows it. No
second request.

Download (any state except loading and not available):
1. User activates "Download" in the footer; the store calls `getDocumentFile`.
2. On success the store hands the `Blob` and name to `saveBlobAsFile` in `shared/util`: create an
   object URL, click a temporary `<a download>`, revoke the URL in a `finally`. The name is read
   from `Content-Disposition` `filename*` (decoded), falling back to the `fileName` passed to
   `open`.
3. A PDF already fetched for the preview is reused (the store keeps the `Blob` until `close()`).
4. On failure the footer shows "The download failed. Try again." (`role="alert"`) and the button
   is usable again.

A Blob, not a plain link, because ADR 0012's ownership seam will add credentials a plain
`<a href>` does not carry; the Blob path reuses `HttpClient` interceptors and the fetched PDF.

Failure (file gone from disk): `TryOpenRead` null → `FileMissing` → 404 `code:
Documents.FileMissing` → state `notAvailable` → not-available message, no Download (AC5).

## 5. UX

Role: delivery manager (from the story). Entry points: Requirements step row action; Blueprint
step "View documents" menu. One dialog for both. Specs: `docs/ux/redesign.md` §6.3 and §6.4.

Requirements step row (Preview first in the row's actions, before Delete), shown when
`canPreview`; accessible name "Preview Payroll-requirements.pdf":
```
| Payroll-requirements.pdf  2.4 MB  Ready  42 chunks   [Preview] [Delete] |
```

Blueprint step, summary area, right of the heading:
```
Technology blueprint                          [View documents v]
                                              | Payroll-requirements.pdf |
                                              | Policy-handbook.docx     |
```
`rm-overflow-menu` with `triggerText` "View documents"; items are `DocumentRowsStore` rows with
`canPreview` (`fileName`). Hidden when there are none.

Dialog (`rm-dialog` size `lg`, title = `fileName`, header close "Close preview"):
```
+-- Payroll-requirements.pdf -------------------------- [x] --+
| Page 3 of 12                                                |
| +--------------------------------------------------------+  |
| |  rendered page (canvas + selectable text layer)        |  |
| +--------------------------------------------------------+  |
| (scroll region, all pages)                                  |
|                                         [Download] [Close]  |
+-------------------------------------------------------------+
```
Footer: secondary `Download` (leading icon, text always visible) and `Close`.

Word: `h3`-`h6` (level 1 → h3, 4+ → h6), `p`, `ul`/`ol` (nested by `level`), `table` with `th
scope="col"` when `hasHeaderRow`, each table in a focusable labelled scroll region. Note above:
"Preview shows text, lists and tables. Images, headers and footers are not shown."

Text (`rm-text-preview`, inputs `text`, `isTruncated`): one `<pre>`-style block (`white-space:
pre-wrap; overflow-wrap: anywhere`, `--font-family-mono`), interpolation only. Note above:
"Shown as plain text."

States (inside the dialog body):
- Loading: `rm-loading-state` "Opening the document..." (`aria-live` polite). No Download.
- Populated: pdf pages, Word blocks or text. Truncated Word or text: "Showing the first part
  of this document. Download it to read the rest." Download shown.
- Not available (404): `rm-empty-state` "This document is not available. It may have been
  deleted. Upload it again to preview it." No retry, no Download.
- Not supported / unreadable (422): `rm-empty-state` with the ProblemDetails `detail`
  ("... You can download the original."). Download shown.
- Error (network, 5xx, pdf.js `loadFailed`): `rm-error-state` "The preview could not be
  opened." with Retry. Download shown.
- Empty Word (`blocks` empty) or empty text: "This document has no text to show."

Keyboard and focus: focus starts on the close button; Tab goes to the scroll region
(`tabindex="0"`, `role="region"`, label "Document pages" / "Document content" / "Document
text"), then Download, then Close. Escape or Close returns focus to the trigger. After a
download failure, focus stays on Download.

WCAG 2.2 AA: PDF text layer stays selectable; canvas `aria-hidden`; page indicator is text;
buttons ≥24 px; nothing hover-only; no animation.

Tokens: none new (`--size-dialog-lg`; pages `--color-surface`, gap `--space-4`). Add "Document
preview dialog" under Dialog usage examples in the design-system change log.

## 6. Tests

- **Domain.Tests**: the three new errors' codes and types.
- **Application.Tests** (NSubstitute): file handler: not found, file missing, pdf, docx, pptx,
  text → octet-stream, pasted → name ends `.txt`, uploaded name passed through. Preview handler:
  pdf, docx blocks, text, Markdown and pasted text → Text, over the cap → truncated at the cap
  (also not inside a surrogate pair), BOM stripped, pptx/OLE/zip/binary → PreviewNotSupported,
  reader failure → PreviewUnreadable, `Queued` and `Failed` documents still preview, stream
  disposed on every path. `TextPreviewReader`: empty, exact cap, cap + 1.
- **Infrastructure.Tests**: `TryOpenRead` null when missing, readable with `FileShare.Delete`;
  `OpenXmlWordPreviewReader` on generated fixtures (`tests/PlanForge.Testing.Documents`):
  heading levels (style and outline), nested and ordered lists, table with header row, empty
  paragraphs skipped, truncation at the cap, package-limit breach → failure;
  `DocumentPreviewOptions` validation.
- **Api.IntegrationTests**: `/file` exact headers and Content-Type for PDF and docx; HTML
  uploaded as `.txt` served as `application/octet-stream` with `sandbox` CSP; pasted text
  downloads as `Pasted text.txt`; another project's and another owner's id → 404; file deleted
  from disk → `Documents.FileMissing`; `/preview` 200 Pdf, Word and Text shapes (`<script>` text
  comes back verbatim), 422 codes.
- **ArchitectureTests**: unchanged rules still pass (OpenXml stays in Infrastructure).
- **Web (Vitest)**: `canPreview` per row (uploaded, pasted, pptx, uploading without id);
  `DocumentPreviewStore` transitions for pdf, word and text, abort on close, error mapping by
  status and `code`, download success and failure, PDF blob reused; `saveBlobAsFile` creates
  and revokes the object URL (also when the click throws), name parser handles `filename*` and
  the fallback; dialog renders each state and shows Download only where §5 says;
  `rm-text-preview` renders `<script>` as text, keeps line breaks, labelled focusable region,
  truncation note; `rm-word-preview` list levels, header rows, no `innerHTML`; `rm-pdf-pages`
  with pdf.js mocked asserts `isEvalSupported: false`, lazy page render, `loadFailed`;
  Blueprint page: open and close keeps the choice panel state and returns focus to the trigger;
  layout audit on both steps with the dialog open (pdf, text and not-supported states).

## 7. Work breakdown

One developer brief; backend steps 1-3 and frontend steps 4-7 can run in parallel against §3.

1. [developer · add-use-case] Errors, `TryOpenRead` port + adapter, `IWordPreviewReader` port
   and records, both handlers, `TextPreviewReader`, DI, `DocumentPreviewOptions`. Tests in
   Domain and Application.
2. [developer · write-backend-tests] `OpenXmlWordPreviewReader` with fixtures and
   Infrastructure tests.
3. [developer · add-api-endpoint] Both endpoints, `AttachmentHeaders` extraction (deck export
   uses it), integration tests for headers, ownership and pasted download name.
4. [developer · add-angular-feature] Install `pdfjs-dist` 6.5.x (ADR 0064), copy the worker to
   assets in `angular.json`, models, API service methods, `saveBlobAsFile`, `DocumentRow`
   `canPreview`.
5. [developer · build-ui-component] `rm-word-preview`, `rm-text-preview`, `rm-pdf-pages`,
   `rm-document-preview-dialog` (with Download footer), Preview row action (`RowAction
   'preview'`, output `previewRequested` through document list to the documents page).
6. [developer · add-signal-store] `DocumentPreviewStore` at the frame page (open, close, retry,
   download); dialog in the frame template; Blueprint "View documents" menu.
7. [developer · write-frontend-tests] Specs in §6 and the layout audit.
8. [developer · update-codebase-tour] Tour entry for the preview flow; design-system change log
   line; `.claude/rules/architecture.md` third-party row for `pdfjs-dist` goes to devex (§8).

## 8. Risks

- Large PDFs and downloads are held whole in browser memory (server stays streamed, NFR-2); the
  upload limit bounds it. pdf.js is a lazy chunk of about 1 MB on first open.
- A text file at the cap sends up to 200,000 characters in one JSON response; tunable in
  `DocumentPreviewOptions`.
- A future evidence jump needs `documentId` on `ChoiceEvidence` (today only `documentName`,
  `location`); PDF location → page, Word section → heading block.
- `.claude/rules/architecture.md` third-party table should list `pdfjs-dist` (web only); that
  file is devex-owned.

No open questions.

## 9. ADRs

- [0063 Owner-checked document file endpoint and Word preview blocks](../adr/0063-owner-checked-document-file-endpoint-and-word-preview-blocks.md) (Accepted)
- [0064 PDF preview renders with pdf.js](../adr/0064-pdf-preview-with-pdfjs.md) (Accepted)
