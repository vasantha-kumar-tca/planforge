# 0026. Ingestion job state lives on the document row, with one cross-owner recovery query

- **Status**: Accepted (2026-11-30)
- **Date**: 2026-11-28
- **Extends**: [ADR 0011](0011-large-document-ingestion-pipeline.md) (ingestion pipeline),
  [ADR 0012](0012-single-user-v1-with-ownership-seam.md) (ownership seam),
  [ADR 0019](0019-postgresql-on-localhost-for-the-app-database.md) (PostgreSQL). None is
  superseded: 0019 already moved job state from SQLite to PostgreSQL; this ADR decides its shape.

## Context

Uploaded documents are processed by a background worker fed by an in-memory `Channel`
(ADR 0011). A `Channel` is lost when the process stops, and the blueprint (NFR-3) says an
interrupted job is resumed or marked failed after a restart, never left "in progress". ADR 0011
said "job state lives in SQLite"; ADR 0019 replaced SQLite with PostgreSQL but did not say what
the job state is or how recovery finds it.

Two forces pull against each other:

- Recovery runs at startup, before any request, so there is no current user. It must find the
  unfinished documents of **every** owner.
- ADR 0012 puts a global owner query filter on every owned table and says
  `IgnoreQueryFilters()` must never appear outside migrations (its wording also allows "admin
  code", which this app does not have), because one unfiltered query can leak another user's
  data. So today the only allowed place is `Persistence/Migrations/`.

A separate job table would also need writing in the same transaction as the document, or a crash
between the two writes leaves a document that no job will ever pick up.

## Decision

- **The document row is the job.** `RequirementsDocument.Status` (`Queued`, `Checking`,
  `Extracting`, `Chunking`, `Ready`, `Failed`) and `ProcessingAttempts` are the only job state.
  There is no jobs table. The `Channel` carries `IngestionJob(DocumentId, OwnerId)` as a wake-up
  signal only; losing it loses nothing.
- **The file is stored before the row exists.** The upload writes `<data folder>/documents/<id>`
  first and inserts the row as `Queued` only when the file is complete, so a row always has a
  whole file. A crash mid-upload leaves only an orphan file.
- **Startup recovery** runs in `IngestionRecoveryService.StartAsync` (a hosted service registered
  after `DatabaseInitializer` and before the worker, so it finishes before requests are served):
  1. One cross-owner query lists `(DocumentId, OwnerId)` of documents not `Ready` or `Failed`,
     and the set of all document IDs.
  2. For each unfinished document it opens a DI scope whose `ICurrentUser` is that owner
     (`JobCurrentUser`, ADR 0012) and calls the Application use case
     `RecoverInterruptedDocument`. Below `Ingestion:MaxProcessingAttempts` the document goes back
     to `Queued` and is enqueued; at the limit it is marked `Failed` with a message.
  3. Files in the documents folder whose name is not a known document ID are deleted.
- **The one sanctioned unfiltered query** lives in a single Infrastructure class,
  `IngestionRecoveryQueries`. It selects IDs and owners only, never document content, and is not
  reachable from any request. Every other read stays owner-filtered.
- **Processing is idempotent**: a run starts from `Queued`, deletes the document's existing chunks
  and re-reads the stored file, so re-queuing is always safe. A job for a document that is no
  longer `Queued` (duplicate wake-up) or no longer exists (deleted) does nothing.
- The planning worker (Day 4) may reuse this pattern for `PlanningRun`; its own plan decides.

## Alternatives considered

- **An `IngestionJobs` table without an owner filter**: explicit, but two writes per upload
  that must share a transaction, a second source of truth that can disagree with the document
  status, and still an unfiltered query.
- **Recover inside the built-in user's scope**: no unfiltered query, but it only works while
  there is exactly one user and silently skips other owners' documents once sign-in arrives.
- **Mark every unfinished document Failed at startup, never resume**: simplest, but a restart
  during a long upload queue fails documents that would have succeeded; the user re-uploads.
- **Hangfire or Quartz**: rejected in ADR 0011 (more than an in-process queue needs; LGPL).

## Consequences

- Positive: one source of truth; no dual write; recovery is a few lines; orphan files from
  crashes or failed deletes are cleaned up at the next start.
- Negative: ADR 0012's "no `IgnoreQueryFilters()`" rule gains one named exception that reviewers
  must know about. Recovery cost grows with the number of document IDs (one ID column scan per
  start; fine for v1).
- Enforcement: an architecture test scans `src/**/*.cs` and fails if `IgnoreQueryFilters` appears
  anywhere except `Persistence/Migrations/` and `IngestionRecoveryQueries.cs`; the review
  checklist names the same exception; an integration test seeds unfinished documents for two
  owners and checks both are recovered. Details: [plan](../plans/projects-ingestion.md).
