# Plan: projects and the ingestion pipeline, text formats (Day 3a)

**Gate 1: approved (2026-11-30).** Branch `feat/projects-ingestion`. Status: built, in review; this
plan records the as-built design. ADRs: [0011](../adr/0011-large-document-ingestion-pipeline.md)
(its SQLite job store was replaced by PostgreSQL in [0019](../adr/0019-postgresql-on-localhost-for-the-app-database.md)),
[0012](../adr/0012-single-user-v1-with-ownership-seam.md), [0020](../adr/0020-ef-core-migrations-are-generated-code.md),
[0021](../adr/0021-api-may-use-the-domain-result-types.md), [0023](../adr/0023-application-calls-on-demand-library-facades.md),
new [0026](../adr/0026-ingestion-job-state-on-the-document-row.md). UX spec:
[docs/ux/projects.md](../ux/projects.md). Day 3b adds PDF, DOCX, PPTX: [pdf-office-extraction.md](pdf-office-extraction.md).

## 1. Goal

The delivery manager creates projects (name, whole weeks), opens one, and adds requirements by
pasting text or uploading `.txt`/`.md`/`.markdown` files up to 100 MB. Each document shows live
stages and a percentage, ends Ready with a chunk count or Failed with a clear reason, and can be
deleted. Day 4 then reads clean, located chunks. Satisfies AC1 to AC11. No LLM call anywhere.

## 2. Design

**Domain.** `Project` aggregate with `ProjectLimits` (D2). `RequirementsDocument` is a state
machine `Queued > Checking > Extracting > Chunking > Ready`, any non-terminal state to `Failed`.
`DocumentChunk` is a separate entity with `SourceLocation`. `DisplayFileName` is never used in a
path. `IngestionPolicy`; `ErrorType.TooLarge` maps to 413 (ADR 0021).

**Application.** Project use cases (`List`, `Get`, `Create`, `Update`, `Delete`, `GetProjectRules`)
and document use cases (`UploadRequirementsDocument`, `ProcessRequirementsDocument`,
`RecoverInterruptedDocument`, `FailUnprocessedDocument`, `DeleteRequirementsDocument`,
`GetRequirementsDocument`, `WatchDocumentProgress`); ports in §3.1. Pure, unit-tested helpers:
`LimitedReadStream`, `ContentSniffer`, `DocumentExtractorSelector` (builds `UnsupportedType` from
every registered extractor's extensions, so 3b's message updates itself), `StructureAwareChunker`.
- `FailUnprocessedDocument` marks a document Failed `ProcessingError` and deletes its chunks after
  an unexpected worker exception (§4).
- `DocumentProgress.ToEvent()` is public here because the Api may not use the Domain status enum.
- Delete handlers stop a running job first (D3), delete rows and files, then call
  `IIngestionProgressPublisher.Close` after the save.
- References `Microsoft.Extensions.Logging.Abstractions` for the `TooManyChunks` warning log (a
  `Microsoft.Extensions.*` abstraction; no ADR needed).

**Infrastructure.** EF configurations, owner filters, repositories, generated migration (§3.5).
`LocalDocumentFileStore` (`<DataFolder>/documents/<documentId>`, opened with `FileShare.Delete`).
`PlainTextExtractor` (`.txt`) and `MarkdownExtractor` (`.md`, `.markdown`, pasted text, D4).
`ChannelIngestionJobScheduler` implements `IIngestionJobScheduler` (was `IIngestionJobQueue`;
CA1711 rejects the "Queue" suffix). `IngestionProgressHub` is publisher and feed: one bounded
`DropOldest` channel per watcher, so a slow client never loses the final event.
`ActiveIngestionJobs` implements `IIngestionCancellation`. `IngestionWorker` runs one job at a
time as the owner. `IngestionRecoveryService` (ADR 0026) depends on the concrete
`LocalDocumentFileStore` to list orphan files: only it knows the folder, and a port for one caller
would be speculative.

**Api.** `ProjectEndpoints`, `DocumentEndpoints`. The upload route raises
`IHttpMaxRequestBodySizeFeature` to `MaxFileBytes + 1`, read through `GetProjectRulesHandler`, so
the use case, not Kestrel, detects the overflow and returns 413. SSE via
`TypedResults.ServerSentEvents`.

**Web** (`features/projects/`, routes `/projects`, `/projects/:projectId`): pages, forms (upload
pre-checks `File.size`), an API service (`EventSource` closed on a terminal event), two stores.

Patterns: Strategy (extractors), Adapter (file store), Observer (progress hub), State machine
(document status).

## 3. Contracts

### 3.1 Ports (Application)

```csharp
public interface IDocumentTextExtractor {
    DocumentFormat Format { get; }
    IReadOnlyList<string> AcceptedExtensions { get; }            // used in messages and rules
    bool CanExtract(ExtractionCandidate candidate);
    IAsyncEnumerable<Result<ExtractedPart>> ExtractAsync(Stream content, CancellationToken cancellationToken); }
public sealed record ExtractionCandidate(ContentSignature Signature, string Extension, DocumentSource Source);
public sealed record ExtractedPart(IReadOnlyList<ExtractedLine> Lines, int? PageNumber, int? SlideNumber, int? PercentComplete);
public sealed record ExtractedLine(int Number, string Text, int? HeadingLevel);
public interface IDocumentFileStore {
    Task<long> WriteAsync(DocumentId id, Stream content, CancellationToken cancellationToken);
    Stream OpenRead(DocumentId id);
    Task DeleteAsync(DocumentId id, CancellationToken cancellationToken); }   // missing file is fine
public sealed record IngestionJob(DocumentId DocumentId, UserId OwnerId);
public interface IIngestionJobScheduler { ValueTask ScheduleAsync(IngestionJob job, CancellationToken cancellationToken); }
public interface IIngestionCancellation { Task StopProcessingAsync(DocumentId id, CancellationToken cancellationToken); }
public interface IIngestionProgressPublisher {
    void Publish(DocumentProgress progress);
    void Close(DocumentId id); }                 // completes watchers of a deleted document, no event
public interface IIngestionProgressFeed { IngestionProgressSubscription Subscribe(DocumentId id); } // IAsyncDisposable, ReadAllAsync
public sealed record DocumentProgress(DocumentId DocumentId, DocumentStatus Status, int? Percent, int? ChunkCount, DocumentFailure? Failure); // public ToEvent()
public sealed record FailUnprocessedDocumentCommand(DocumentId DocumentId);
```

Also `IProjectRepository`, `IRequirementsDocumentRepository`, `IDocumentChunkStore`
(`AddRangeAsync`, `DeleteForDocumentAsync`). A `Result` failure from `ExtractAsync` ends extraction.

### 3.2 Endpoints

All under `/api/projects`; another owner's ID gives 404 (ADR 0012).

| Method and route | Body | Success | Failures |
|---|---|---|---|
| `GET /` | - | 200 `ProjectSummaryResponse[]` (by name, then ID) | - |
| `GET /rules` | - | 200 `ProjectRulesResponse` | - |
| `POST /` | `ProjectRequest` | 201 `ProjectDetailResponse` | 400 |
| `GET /{projectId:guid}` | - | 200 `ProjectDetailResponse` | 404 |
| `PUT /{projectId:guid}` | `ProjectRequest` | 200 `ProjectDetailResponse` | 400, 404 |
| `DELETE /{projectId:guid}` | - | 204 (stops its processing documents first) | 404 |
| `POST /{projectId:guid}/documents?fileName=` | raw bytes; paste as `text/plain`, no `fileName` | 202 `DocumentResponse`, `Location` | 400 empty, 404, 413 |
| `GET /{projectId:guid}/documents/{documentId:guid}` | - | 200 `DocumentResponse` | 404 |
| `DELETE /{projectId:guid}/documents/{documentId:guid}` | - | 204 (stops processing first) | 404 |
| `GET /{projectId:guid}/documents/{documentId:guid}/events` | - | `text/event-stream` | 404 before the stream |

```csharp
public sealed record ProjectRequest(string? Name, int? DurationWeeks);   // missing: field message, not a binding error
public sealed record ProjectSummaryResponse(Guid Id, string Name, int DurationWeeks, int DocumentCount, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
public sealed record ProjectDetailResponse(Guid Id, string Name, int DurationWeeks, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, IReadOnlyList<DocumentResponse> Documents); // oldest first
public sealed record DocumentResponse(Guid Id, Guid ProjectId, string FileName, string Source, string? Format, long SizeBytes,
    string Status, int ProcessingAttempts, int? ChunkCount, DocumentFailureResponse? Failure, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
public sealed record DocumentFailureResponse(string Code, string Message);
public sealed record ProjectRulesResponse(int MaxNameLength, int MinDurationWeeks, int MaxDurationWeeks,
    long MaxFileBytes, IReadOnlyList<string> AcceptedFileExtensions, int MaxChunksPerDocument);
```

### 3.3 SSE

Event `progress`, `data` = `DocumentProgressEvent { documentId, status, percent, chunkCount,
failure }`. The handler subscribes before reading the database snapshot, which is sent first, so
no transition is lost. The stream ends after `Ready` or `Failed`, or with no event when the
document is deleted (`Close`). Percent is bytes read while `Extracting`, sent when the whole
percent changes, null otherwise, and not stored.

### 3.4 ProblemDetails and stored failures

Validation 400: message in `errors.<key>[0]`, keys `name`, `durationWeeks`, `content` (empty
upload). Others (404, 413): message in `detail`, plus `extensions.code`.

| Code | Where | Message |
|---|---|---|
| `Projects.NameRequired` / `NameTooLong` | 400 | `Enter a project name.` / `The project name can have at most 100 characters.` |
| `Projects.DurationWeeksRequired` / `DurationWeeksOutOfRange` | 400 | `Enter the duration in whole weeks from 1 to 104.` |
| `Projects.ProjectNotFound`, `Documents.DocumentNotFound` | 404 | `This project / document no longer exists.` |
| `Documents.Empty` | 400 | `The document is empty.` |
| `Documents.TooLarge` | 413 | `The file is larger than the 100 MB limit. Split it into smaller documents.` |
| `Documents.UnsupportedType` | Failed | `This file type is not supported. Accepted types: .txt, .md or .markdown. Paste the text instead, or save it as .txt, .md or .markdown.` |
| `Documents.NotUtf8Text` | Failed | `The file is not UTF-8 text. Save it as UTF-8 and upload it again.` (D5) |
| `Documents.NoText` | Failed | `The document contains no text.` |
| `Documents.TooManyChunks` | Failed | `This document needs more than 500 chunks; the limit is 500. Split the document into smaller documents.` |
| `Documents.ProcessingInterrupted` | Failed | `Processing was interrupted 3 times. Upload the document again.` |
| `Documents.ProcessingError` | Failed | `Processing failed unexpectedly. Upload the document again.` |

Numbers come from `IngestionPolicy`/`ProjectLimits`. Extension lists are joined naturally
("a or b", "a, b or c"). Stored messages are user copy only; operator detail goes to a Warning log.

### 3.5 EF model (`AddProjectsAndDocuments`, generated)

Tables `Projects`, `RequirementsDocuments` (FK to `Projects`, **cascade**) and `DocumentChunks`
(PK `DocumentId` + `Index`, FK to `RequirementsDocuments`, **cascade**). Every table has an indexed
`OwnerId`; enums are stored as text; lengths follow the domain limits (name 100, file name 255,
heading path 1000). FKs only, no navigations between aggregates. Use cases delete files after commit.

### 3.6 Configuration (`Ingestion`)

`DataFolder` `"data"` (gitignored), `MaxFileBytes` 104857600, `MaxChunksPerDocument` 500,
`ChunkCharacterBudget` 48000 (D1), `ChunkOverlapCharacters` 400, `MaxProcessingAttempts` 3.
Validated on start: folder set; sizes > 0; overlap < budget / 4.

### 3.7 Angular (`models/project.model.ts`, `models/document.model.ts`)

Interfaces mirror §3.2 and §3.3 in camelCase with `readonly` fields: `ProjectRequest`,
`ProjectSummary`, `ProjectDetail`, `ProjectRules`, `RequirementsDocument`, `DocumentFailure`,
`DocumentProgressEvent`. String unions: `DocumentStatus` (the six statuses), `source`
(`'Pasted' | 'Uploaded'`), `format` (`'PlainText' | 'Markdown' | null`). The view model adds a
client-only `'Uploading'` state before the 202. Pasted rows have `fileName` "Pasted text".

## 4. Flow

**Main (AC5).** Upload: a declared length over the limit gives 413 at once; else write through
`LimitedReadStream`, save the row `Queued`, `ScheduleAsync`, 202. The worker runs `Checking`,
`Extracting` (percent events), `Chunking`, `Ready`; each status is saved before it is published.

**Failure (AC8).** The 501st chunk stops reading, deletes the chunks, `Failed TooManyChunks`.

**Worker exceptions.** An unexpected exception, or an `OperationCanceledException` that is neither
the run's own cancellation (delete, D3) nor host shutdown: log, `FailUnprocessedDocument`
(`ProcessingError`), continue with the next job. Host shutdown leaves the status for recovery.

**Restart (AC9).** `IngestionRecoveryService` re-queues unfinished documents or fails them at 3
attempts, and deletes orphan files.

## 5. Tests

| AC | Tests |
|---|---|
| 1, 2, 3 | `ProjectDetails` bounds; handlers; Api create/list/open/edit/delete, 400 keys, cascade. |
| 4, 5 | Api paste and 20 MB Markdown reach `Ready` over SSE: stages in order, rising percent, locations; chunker unit tests. |
| 6 | `LimitedReadStream` edges; Api small `MaxFileBytes`: 413, no file, no row. |
| 7 | `ContentSniffer`; selector; Api each case `Failed` with the joined extension list. |
| 8 | Process handler with fake extractor and small cap; Api. |
| 9 | `RecoverAfterRestart`; recovery against PostgreSQL (two owners, cap, orphan file); Api restart. |
| 10 | `DisplayFileName` (traversal, control and bidi characters, 300 chars); Vitest renders text. |
| 11 | Api delete 204, chunks and file gone; delete during `Extracting`; SSE watcher completed by `Close`. |

Also: extractors (`.markdown`); hub (`Close`); worker (unexpected exception and foreign OCE fail
the document, next job runs); `FailUnprocessedDocument`; `IgnoreQueryFilters` architecture test.

## 6. Work breakdown

Steps 0 to 8 (UX spec, domain, persistence, use cases, worker and extractors, endpoints, web,
tests) and step 10 (review checklist names the one `IgnoreQueryFilters` file) are done.

Remaining:
9. **docs-sync** · `update-codebase-tour`, `update-adr-index`: tour entries for Projects,
   Documents, worker and chunker; `docs/architecture.md` ingestion section (job state, recovery,
   3a formats).

## 7. Risks and decisions

Risks: a browser may show a network error instead of the 413 when the server stops reading
early (the client pre-check covers the normal case); one worker processes jobs in order.

Decisions (approved 2026-11-30):
- **D1** `ChunkCharacterBudget` 48 000 (about 12 000 tokens), so 20 MB fits in 500 chunks (AC5).
- **D2** Maximum duration 104 weeks.
- **D3** Deleting a document that is processing stops it and deletes it (no 409).
- **D4** Pasted text is treated as Markdown.
- **D5** Non-UTF-8 text is rejected with "save as UTF-8" (no code-page guessing).
- **D6** After a restart, unfinished documents are re-queued up to 3 attempts, then Failed.
- **D7** A 413 upload leaves no document row; the message shows at the upload control only.
- **D8** `Queued` is shown as a stage before `Checking`.
- **D9** ADR 0026 is accepted.

## 8. ADRs written

- [0026](../adr/0026-ingestion-job-state-on-the-document-row.md): the document row is the job;
  startup recovery with one cross-owner query. No new third-party package.
