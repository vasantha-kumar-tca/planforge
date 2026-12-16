# 0063. Owner-checked document file endpoint and Word preview blocks

- **Status**: Accepted (approved at gate 1, 2026-12-15)
- **Date**: 2026-12-15
- **Extends**: [ADR 0011](0011-large-document-ingestion-pipeline.md) (ingestion pipeline),
  [ADR 0012](0012-single-user-v1-with-ownership-seam.md) (ownership seam),
  [ADR 0026](0026-ingestion-job-state-on-the-document-row.md) (job state on the document row)

## Context

Delivery managers want to read an uploaded requirements document inside PlanForge while they
review the blueprint ([plan](../plans/document-preview.md)). Today no endpoint returns the
original bytes. Uploaded files are untrusted (NFR-4): a file named `.txt` may hold HTML or
script, and a browser that renders it as a page would run that script on our origin. The file
must reach only its own project's owner, and must work for documents that are still queued,
being ingested or failed, because the stored file exists before ingestion ends.

Word files also need a readable rendering. Browsers cannot show `.docx`. We already parse
`.docx` safely with `DocumentFormat.OpenXml` in `Infrastructure/Documents/` (bounded by
`OpenXmlGuard` and the package limits that stop zip bombs).

## Decision

1. We add `GET /api/projects/{projectId}/documents/{documentId}/file`. A use case loads the
   document with `FindInProjectAsync` (owner and project checked; anything else is 404), opens
   the stored file through `IDocumentFileStore.TryOpenRead`, and sets the Content-Type from the
   **sniffed bytes** (`DocumentContentInspector`), never from the file name or the upload's
   header: `application/pdf`, the `.docx` or `.pptx` MIME type, otherwise
   `application/octet-stream`. It never returns `text/html` or `text/plain`. The Angular app
   saves it as a download through `HttpClient` (a `Blob` and an object URL), so the endpoint
   stays `attachment` for every document; a pasted document is named `<name>.txt`.
2. The response always carries `X-Content-Type-Options: nosniff`,
   `Content-Disposition: attachment` with `filename` and `filename*`,
   `Content-Security-Policy: default-src 'none'; sandbox`, `Cache-Control: no-store` and
   `Cross-Origin-Resource-Policy: same-origin`. It streams the file (NFR-2).
3. We add `GET .../documents/{documentId}/preview`, which returns a JSON description: the kind
   (`Pdf`, `Word` or `Text`) and, for Word, a **structured block list** (headings, paragraphs,
   list items, tables) read by a new Infrastructure adapter behind the port
   `IWordPreviewReader`. For `Text` (pasted text, `.txt`, `.md`, anything the sniffer calls
   UTF-8 text) it returns the text, cut at `DocumentPreview:MaxTextCharacters` with
   `isTruncated`. The Angular app renders blocks and text with templates and interpolation
   only, never as HTML; Markdown is shown as its source, not rendered.
4. A missing file on disk is the error `Documents.FileMissing` (404); unsupported content (pptx,
   legacy `.doc`, other binaries) is `Documents.PreviewNotSupported` (422); an unreadable Word file is
   `Documents.PreviewUnreadable` (422).

## Alternatives considered

- **Serve the file `inline` and show it in an iframe**: the browser would decide how to render
  it. A mislabelled HTML file could run script; Chrome's PDF viewer also refuses to load under a
  CSP `sandbox`, so we could not have both safety and the built-in viewer.
- **Client-side `.docx` renderer (`docx-preview`, `mammoth`)**: both build HTML from untrusted
  content and inject it into the DOM, which needs sanitising or an iframe sandbox, adds a
  package and brings styles that fight the design system.
- **Convert Word to PDF or HTML on the server (LibreOffice)**: a large native dependency and a
  process to run on every demo machine, for a read-only view.

## Consequences

- Positive: no uploaded content ever executes; the owner rule is the same one every document
  endpoint uses; Word headings become addressable blocks, which a later evidence jump can
  target (docx evidence cites sections,
  [ADR 0032](0032-evidence-cites-the-section-where-the-quote-starts.md)).
- Negative: the Word preview drops images, headers, footers, footnotes and comments, and shows
  plain formatting (no fonts or colours); a note in the UI says so. Very long files are cut at
  `DocumentPreview:MaxWordBlocks` and flagged `isTruncated`.
- Enforcement: API integration tests assert every header and the sniffed Content-Type
  (including HTML uploaded as `.txt` served as `application/octet-stream`); the existing
  `DependencyRuleTests` keep OpenXml in Infrastructure; the frontend lint bans `innerHTML`
  bindings in review.
