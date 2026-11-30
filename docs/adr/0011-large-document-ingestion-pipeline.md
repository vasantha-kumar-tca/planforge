# 0011. Large-document ingestion pipeline

- **Status**: Accepted; superseded in part by
  [0014](0014-deterministic-planning-workflow-with-csharp-allocation.md) (the shape of
  `IRequirementsDocumentSource`) and by
  [0019](0019-postgresql-on-localhost-for-the-app-database.md) (job state lives in PostgreSQL,
  not SQLite); the rest stands
- **Date**: 2026-11-27

## Context

Requirements arrive as pasted text or as `.txt`, `.md`, text-based `.pdf`, `.docx` or `.pptx`
files of up to 100 MB ([blueprint](../product/blueprint.md) FR-5 to FR-8, NFR-1 to NFR-4). Such
a file cannot be buffered in memory, processed inside the HTTP request, or sent to a model in one
prompt: its text is far larger than any model context. The document is also untrusted: it can
contain hidden instructions (prompt injection), malformed PDFs, or zip bombs disguised as
Office files. Technology is implied by the prose, not marked with keywords, so every
classification must cite a passage the user can check. The agents library must stay free of
ASP.NET Core, EF Core and app code ([ADR 0002](0002-reusable-agents-library.md)).

## Decision

We split the work into **ingestion** (deterministic C#, no LLM, in the app) and **analysis**
(map-reduce with an LLM, in the agents library).

- **Api**: `POST /api/projects/{projectId}/documents?fileName=...` takes the raw file as the
  request body (pasted text is sent the same way as `text/plain`). For this route only, the
  endpoint lifts the server's request body limit (`IHttpMaxRequestBodySizeFeature`), so the
  size rule has one home: the use case below. It passes `Request.Body` as a `Stream` to the use
  case and maps the result: `202 Accepted` with the document ID, or `413` ProblemDetails when
  the use case reports *document too large*. `GET .../documents/{id}/events` streams progress
  with server-sent events (`TypedResults.ServerSentEvents`).
- **Application** (`Documents/` feature): `UploadRequirementsDocument` copies the stream through
  a size-limiting stream to the `IDocumentFileStore` port. It is the **only** place the
  `Ingestion:MaxFileBytes` limit (100 MB) is enforced: the stream stops reading as soon as the
  limit is crossed, the partial file is deleted, and the use case returns a *document too large*
  `Result` failure. On success it enqueues an ingestion job (`IIngestionJobQueue`).
  `ProcessRequirementsDocument` sniffs the type from magic bytes, calls the matching
  `IDocumentTextExtractor` (one per format, Strategy pattern), runs the `StructureAwareChunker`
  and stores the chunks. Progress goes to `IIngestionProgressPublisher`.
- **File names**: the stored file is named by the generated document ID
  (`<data folder>/documents/<documentId>`). `fileName` is display metadata only: it is never
  part of a path, it is sanitised for display (control characters removed, length capped) and
  rendered as text.
- **Domain**: `RequirementsDocument` (owner, project, display file name, format, size, status
  with allowed transitions, rejection reason) and `DocumentChunk` (owner, index, text,
  `SourceLocation` as page, slide, heading path or line range). `DocumentChunk` carries its own
  `OwnerId` because the document source adapter queries chunks directly
  ([ADR 0012](0012-single-user-v1-with-ownership-seam.md)).
- **Infrastructure**: local file store under a configured data folder; extractors on PdfPig and
  the Open XML SDK ([evaluation](../dependencies/document-text-extraction.md)); a `Channel`-based
  queue with a `BackgroundService` worker. Job state lives in SQLite, so after a restart
  unfinished jobs are re-queued.
- **Chunking**: split on natural units (page, slide, heading section), merge small neighbours
  and split oversized ones at paragraph and then sentence boundaries, up to a configured
  character budget with a small overlap. Pure C#, unit-tested. Characters, not tokens: the
  tokenizers of models behind a remote endpoint are not available locally, so the budget is a
  conservative character count per model in configuration.
- **Analysis (agents library)**: a new port `IRequirementsDocumentSource` streams the chunks of
  all ready documents of a project (`IAsyncEnumerable<RequirementsChunk>`; a project can have
  several documents, and each chunk's location names its document). The **Requirements
  Analyst** agent (map) reads one chunk and returns structured evidence: capabilities,
  technology statements classed as mandated or preferred, and verbatim quotes with their
  location. It has **no tools**. A C# reducer merges and de-duplicates evidence and **drops any quote not found verbatim** in its
  chunk. The Solution Architect and Task Decomposer read the reduced `RequirementsDigest`, not
  the document. Map calls run with a configured parallelism and emit progress events.
- **Untrusted input**: anything taken from a document is data, wherever it goes next.
  - Chunk text goes to the Requirements Analyst only inside a delimited data block whose prompt
    says it is data.
  - The digest's evidence (verbatim quotes) is passed to the Solution Architect and the Task
    Decomposer in the same kind of delimited data block, never merged into their instructions.
  - Every structured output is schema-validated. Every tool argument an agent sends (member
    IDs, skill names, hours) and every tag it proposes is re-checked in C#: unknown IDs are
    rejected, and C# sets the Pool-Aligned and Recommended tags from the pool count. A quoted
    instruction in a document can therefore change neither a tool call's effect nor a tag.
  - Document text is rendered as text in Angular.
- **Limits and rejections** (configured, not hard-coded): `Ingestion:MaxFileBytes` (100 MB) per
  file; a cap on extracted characters; for Office files, a cap on the number of entries in the
  ZIP package (`Ingestion:MaxPackageEntries`, counted from the ZIP central directory with the
  BCL's `System.IO.Compression` before the Open XML SDK opens the file) and a cap on
  uncompressed part size; legacy `.doc`/`.ppt` (OLE signature), encrypted PDFs and PDFs with
  almost no text per page (scanned) are rejected with a clear reason.
- **Chunk cap as a cost safety limit**: `Ingestion:MaxChunksPerDocument` bounds the number of
  map calls. There is no confirmation prompt. The chunker stops as soon as the cap is crossed;
  the document is marked *Failed* before any LLM call, with a message that names the limit, for
  example: "This document needs more than 500 chunks; the limit is 500. Split the document or
  raise `Ingestion:MaxChunksPerDocument`."

## Alternatives considered

- **`IFormFile` or a multipart form**: `IFormFile` reads the whole form before the handler runs
  and spreads limits over form options; `MultipartReader` streams but adds parsing code for one
  file. A raw body is the simplest streaming upload.
- **Processing inside the request**: a 100 MB PDF can take minutes; the request would time out
  and there would be no progress.
- **Microsoft.Extensions.DataIngestion** ([docs](https://learn.microsoft.com/dotnet/ai/conceptual/data-ingestion)):
  good chunker concepts, but its PDF/Office reader is MarkItDown, an external Python tool, and the
  packages are preview. We revisit when it ships native readers.
- **Send the whole text to a long-context model**: fails beyond the context, costs the most,
  and gives weaker, uncheckable citations.
- **Embeddings and retrieval (RAG)**: needs an embedding model and vector store; mandates hide
  anywhere in the text, so the analysis must read every chunk once anyway.
- **Hangfire or Quartz for jobs**: more than one in-process queue needs; Hangfire is LGPL.

## Consequences

- Positive: memory stays flat for any file size; the user sees progress; every Mandated or
  Preferred tag has a checkable, verified citation; the library stays host-independent.
- Negative: map calls scale with document size (cost and time) up to the chunk cap; character
  budgets are estimates. Data leaves the machine for the configured LLM endpoints: chunk text
  and the digest's quotes, and for the later agents the pool data they need (member IDs,
  display names, skills with proficiency, weekly capacity and leave hours). Accepted for this
  POC ([blueprint](../product/blueprint.md) NFR-6).
- Follow-up: a spike confirms PdfPig's memory use on a 100 MB file before Day 3. Done in Day 3b: peak working set 133 MB for a 97 MB text-dense PDF and 59 MB for an image-heavy one, within the 1 GiB and 10 minute thresholds ([results](../plans/pdf-office-extraction.md#7-risks-and-decisions)).
- Enforcement: `DependencyRuleTests`: the ingestion extraction packages (PdfPig,
  DocumentFormat.OpenXml) are referenced directly only by Infrastructure, and nothing new is
  referenced by `src/Agents/**`. The rule is about direct references, so the later deck add-on
  may still take ShapeCrawler, which itself depends on DocumentFormat.OpenXml
  ([NuGet](https://www.nuget.org/packages/ShapeCrawler/)); that package gets its own
  evaluation and ADR. Unit tests for chunker, sniffer, package-entry cap, reducer and quote
  check, and for `UploadRequirementsDocument` returning *document too large* and deleting the
  partial file; an integration test that uploads a file above the limit and gets `413`; a test
  that a `fileName` with path segments (`..\x`) never changes where the file is stored.
