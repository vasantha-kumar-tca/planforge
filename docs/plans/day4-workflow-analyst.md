# Plan: Planning workflow skeleton and Requirements Analyst (backlog item 4b)

Branch `feat/day4-workflow-analyst`. This plan describes what was built: the first slice of the
[agentic architecture](agentic-architecture.md) (§4.1 up to `EvidenceReducer`), on
[ADR 0014](../adr/0014-deterministic-planning-workflow-with-csharp-allocation.md),
[ADR 0023](../adr/0023-application-calls-on-demand-library-facades.md),
[ADR 0026](../adr/0026-ingestion-job-state-on-the-document-row.md) and the MAF facts of
[day4-spikes §8 B](day4-spikes.md#b-maf-api-spike-all-six-pass). Out of scope: Solution
Architect, checkpoint 1, SSE and Angular (4c), retry of a failed run.

## 1. Goal

A user starts planning for a project. In the background, every chunk of the project's ready
documents goes to the Requirements Analyst, a bounded number at a time. C# verifies each quote
against its chunk, cites the page or heading where the quote starts, and reduces the results into
a digest of capabilities and technologies. The run survives a restart and never fails silently.

**Acceptance criteria**

1. Starting planning (`202`) snapshots the ready documents. The Analyst is called once per chunk
   (plus one retry per failed chunk), at most `MapParallelism` at a time. The reduce yields
   de-duplicated capabilities and *Mandated* or *Preferred* technologies, each with a verified
   quote, document name and location. Any completion order gives the same digest.
2. A quote not found in its own chunk (whitespace-normalised, ordinal) or outside the configured
   length is dropped and counted in the log (text only at Debug). A finding left without a
   verified quote is dropped, not downgraded.
3. After a restart the run resumes from the latest checkpoint; at most one batch of K × B chunks
   is sent again. After `PlanningRuns:MaxResumeAttempts` the run is Failed.
4. A chunk that fails after the fallback chain or the repair attempt is retried once at the end;
   if it fails again the run is Failed with `ChunksNotAnalysed` ("N of M chunks could not be
   analysed"). Other codes: `Unexpected`, `LlmNotConfigured`. Status shows the code.
5. A checkpoint from another topology fails the run with `CheckpointNotResumable` ("start a new
   run"); the worker keeps serving other runs.
6. Hostile text reaches the model only JSON-escaped in the `<chunk>` block; the Analyst has no
   tools; non-schema answers are rejected; C# alone sets IDs, locations and the merge.
7. Demo: the sample PDF with an implicit Azure mandate on page 2 yields that technology as
   *Mandated*, quoted, on page 2 (`GET .../evidence`).

## 2. Design

**ReqMapper.Agents.Abstractions** (`Planning/`, contracts only)
- `IPlanningWorkflow` (start, resume after interruption, `TopologyVersion`); ports
  `IRequirementsDocumentSource` and `IPlanningCheckpointStore` as plan §3.1; the records of §3.

**ReqMapper.Agents**
- `Agents/RequirementsAnalyst/`: `ChunkAnalysis` (LLM record) and `RequirementsAnalystStep`
  (prompt plus `<chunk>` block, run by `AgentStepRunner`). `Prompts/RequirementsAnalyst.md`.
- `Analysis/QuoteVerifier`: whitespace-normalised ordinal containment plus length bounds.
- `Analysis/SectionLocator`: maps the normalised match offset back to the original text and
  returns the location of the last section starting at or before it
  ([ADR 0032](../adr/0032-evidence-cites-the-section-where-the-quote-starts.md)).
- `Analysis/EvidenceReducer`: merge, de-duplicate (the first occurrence of a quote in chunk
  order keeps its location), assign `EvidenceId`s, stable order.
- `Workflow/`: `PlanningWorkflowFactory` (graph per run with its K), `Executors/`,
  `PortCheckpointStore`, `PlanningWorkflowFacade`, `PlanningJsonContext`.
- `ReqMapperAgentsOptions`: `MapParallelism` (4, 1–16), `MapBatchSizePerWorker` (2, 1–10),
  `MinQuoteCharacters` (12), `MaxQuoteCharacters` (600).
- Package `Microsoft.Agents.AI.Workflows` 1.28.0
  ([evaluated](../dependencies/agent-framework-workflows.md)).

**ReqMapper.Domain**
- `Planning/PlanningRun`: owner, project, document snapshot, status `Running | Completed |
  Failed`, K, topology version, progress, resume attempts, failure. Illegal moves → Conflict.
- `Planning/WorkflowCheckpoint`, `PlanningRunId`, `PlanningRunErrors` (including
  `ProjectHasActiveRun` and `DocumentInActiveRun` for the delete guards).
- `Documents/ChunkSection(CharacterOffset, SourceLocation)` on `DocumentChunk.Sections`: where
  each merged section starts (ADR 0032).

**ReqMapper.Application** (`Planning/`)
- `StartPlanningRun`: project, ready documents, no Running run; saves through
  `TrySaveNewRunAsync`, so a start that loses a race to a concurrent one gets `409
  RunAlreadyActive`; then schedules a Start job.
- `RunPlanningJob`: opens the facade stream, applies each update (progress; digest saved and
  Completed; failure) and deletes the run's checkpoints after the workflow stream ends, so a
  checkpoint written at the last superstep is not left behind.
- `RecoverInterruptedPlanningRun`: topology check, attempt limit, schedule Resume (Start when no
  checkpoint exists yet). Queries `GetPlanningRun`, `GetPlanningRunEvidence`.
- Ports `IPlanningRunRepository` (runs, digest, `DeleteCheckpointsAsync`, `TrySaveNewRunAsync`)
  and `IPlanningJobScheduler`; `PlanningRunSettings(MapParallelism, MaxResumeAttempts)` from
  Infrastructure, like `ChunkingSettings`.
- Delete project / document refuse with `409` while the project has a Running run.

**ReqMapper.Infrastructure**
- `Agents/EfRequirementsDocumentSource` (maps `Sections`), `Agents/EfPlanningCheckpointStore`
  (prunes to the latest in `SaveAsync`).
- `Planning/ChannelPlanningJobScheduler`, `PlanningJobWorker` (one job at a time, owner scope via
  `JobCurrentUser`), `PlanningRecoveryService` + `PlanningRecoveryQueries` (the second
  `IgnoreQueryFilters` file, foreseen by ADR 0026), `PlanningRunsOptions` (`MaxResumeAttempts` 3).
- Tables for runs, digests (`jsonb`) and checkpoints, owner-filtered, cascading from project and
  run. The checkpoint payload is **`text`, not `jsonb`**: `jsonb` reorders object keys, and MAF's
  polymorphic JSON needs `$type` as the first key, so a `jsonb` round trip breaks resume.
- `DocumentChunks.Sections` (`jsonb`, default `[]`), migration `AddChunkSections`.

**ReqMapper.Api**: `Endpoints/Planning/PlanningRunEndpoints`.

**Patterns**: Map-reduce for the Analyst; Facade (`IPlanningWorkflow`) so Application sees no
MAF type; Adapter (`PortCheckpointStore`, `Ef*`).

## 3. Contracts

```csharp
public interface IPlanningWorkflow
{
    IAsyncEnumerable<PlanningUpdate> StartAsync(StartPlanning request, CancellationToken cancellationToken);
    IAsyncEnumerable<PlanningUpdate> ResumeAfterInterruptionAsync(ResumePlanning request, CancellationToken cancellationToken);
    int TopologyVersion { get; }   // 1 in 4b
}
// IRequirementsDocumentSource, IPlanningCheckpointStore: plan §3.1, unchanged.

public sealed record ProjectRef(Guid ProjectId, IReadOnlyList<Guid> DocumentIds);
public sealed record StartPlanning(PlanningRunId RunId, ProjectRef Project, int ProjectWeeks, int MapParallelism);
public sealed record ResumePlanning(PlanningRunId RunId, int MapParallelism);
public sealed record RequirementsChunk(ChunkPosition Position, string Text, SourceLocation Location)
{   // ADR 0032: 0-based offsets into Text, sorted, first at 0; empty → Location is used
    public IReadOnlyList<SectionStart> Sections { get; init; } = [];
}
public sealed record SectionStart(int CharacterOffset, SourceLocation Location);
public sealed record RequirementsDigest(IReadOnlyList<Capability> Capabilities,
    IReadOnlyList<TechEvidence> Technologies, IReadOnlyList<Evidence> Evidence, int ChunksAnalysed);
public enum FailureCode { ChunksNotAnalysed, LlmNotConfigured, CheckpointNotResumable, Unexpected }
// PlanningUpdate cases: StageProgressed, RequirementsAnalysed(Digest), RunFailed(Stage, Code, Message).
```

`SourceLocation`, `Evidence`, `Capability`, `TechEvidence`: as in plan §3.2.

Departures from plan §3: `ResumeAfterInterruptionAsync` takes `ResumePlanning` because the graph
needs K before the checkpoint loads; `RequirementsDigest` is public because `RequirementsAnalysed`
exposes it. The LLM record `ChunkAnalysis` never carries IDs or locations.

Application: `IPlanningJobScheduler.ScheduleAsync(PlanningJob, ct)`;
`IPlanningRunRepository.TrySaveNewRunAsync(ct) → Task<bool>`.

**Endpoints** (ProblemDetails with `code`)

| Route | Result |
|---|---|
| `POST /api/projects/{projectId}/planning-runs` | `202` `{ runId }` + Location; `404`; `409` run active, also a lost start race; `422` no ready documents |
| `GET .../planning-runs/{runId}` | `200` `PlanningRunResponse`; `404` |
| `GET .../planning-runs/{runId}/evidence` | `200` `RequirementsDigestResponse`; `404`; `409` not Completed |
| `DELETE` project / document (existing) | `409` `Planning.ProjectHasActiveRun` / `Planning.DocumentInActiveRun` while Running |

`PlanningRunResponse(RunId, ProjectId, Status, Stage, ChunksAnalysed, ChunkTotal, Failure?
(Code, Message), CreatedAt, UpdatedAt)`. `RequirementsDigestResponse` mirrors the digest (stance
as string, location flattened).

## 4. Flow

1. `POST` → `StartPlanningRun` → run Running (K, topology, document snapshot) →
   `TrySaveNewRunAsync` (`false` → `409`) → `ScheduleAsync(Start)` → `202`.
2. `PlanningJobWorker` (owner scope) → `RunPlanningJob` → `StartAsync` →
   `InProcessExecution.RunStreamingAsync` with `CheckpointManager.CreateJson(port store)`,
   session ID = run ID.
3. `PlanningStart` counts chunks → `ChunkBatcher` reads K × B chunks → K `ChunkSlice`s.
4. Each `AnalystWorker`: Analyst step (no tools) → `QuoteVerifier` on its own chunk →
   `SectionLocator` locates each quote from its first match → findings or `ChunkFailure`.
5. `EvidenceCollector` (fan-in barrier) keeps findings and failures in checkpointed state, emits
   progress, then sends the next batch, the retry pass, `RunFailure` or `AnalysisComplete`. Each
   superstep → checkpoint → `EfPlanningCheckpointStore.SaveAsync` (prunes).
6. `EvidenceReducer` → `RequirementsAnalysed` → digest saved, run Completed → stream ends →
   `DeleteCheckpointsAsync`.

**Restart**: `PlanningRecoveryService` → `RecoverInterruptedPlanningRun` per Running run: other
topology or MAF `InvalidDataException` → `CheckpointNotResumable`; limit reached → Failed; no
checkpoint → Start; else Resume with the run's K.

**Failure**: a chunk fails twice → `RunFailed(ChunksNotAnalysed)` → run Failed; checkpoints kept
for the later retry feature.

## 5. Tests (fake `IChatClient`, no real LLM)

- **Agents.Tests**: verifier (whitespace, case, absent, length); section location (later
  section, boundary, none → chunk location, repeated quote → first match); reducer (Mandated beats
  Preferred, de-dup keeps the first location, shuffled input → same digest); Analyst step
  (escaping, no tools); workflow (peak ≤ K, retry pass, failure codes, resume never re-sends
  finished chunks, changed K → `CheckpointNotResumable`).
- **Domain.Tests**: `PlanningRun` transitions and attempt limit; `DocumentChunk` sections (sorted,
  first at 0).
- **Application.Tests**: `StartPlanningRun` (404, 422, 409, lost race → 409, job scheduled);
  `RunPlanningJob` (progress, Completed, checkpoints deleted after the stream, `Unexpected`);
  recovery branches; both delete guards; chunker section offsets.
- **Infrastructure.Tests** (PostgreSQL): document source paging and sections; sections `[]`
  default; checkpoint pruning and `$type` kept first; `TrySaveNewRunAsync` race; recovery queries.
- **Api.IntegrationTests**: every status code in §3. **ArchitectureTests**: `IgnoreQueryFilters`
  allow-list, Workflows package only in Agents.
- AC7: a PDF with the mandate on page 2 → digest cites page 2.

## 6. Work breakdown

1. [ai-agent-engineer · add-maf-agent] Abstractions contracts, options, package pin, MAF check.
   **Contract gate** for 2, 4 and 6.
2. [backend-dev · add-domain-model] `PlanningRun`, `WorkflowCheckpoint`, errors.
3. [backend-dev · add-persistence] EF configurations, migration, repository, `Ef*` adapters,
   recovery queries. (after 2)
4. [ai-agent-engineer · write-agent-prompt] prompt, `ChunkAnalysis`, step, verifier, reducer.
5. [ai-agent-engineer · add-workflow-checkpoint] executors, factory, `PortCheckpointStore`,
   facade, registration, README. (after 4)
6. [backend-dev · add-use-case] use cases, scheduler, worker, recovery, delete guards. (after 3)
7. [ai-agent-engineer · add-agent-tool] section citation (ADR 0032, added after the demo):
   `SectionStart`, `Sections`, `SectionLocator`, first-occurrence rule. **Contract gate** for 8.
8. [backend-dev · add-persistence] `ChunkSection`, chunker offsets, `AddChunkSections`, adapter
   mapping. (after 7)
9. [backend-dev · add-api-endpoint] planning-run endpoints. (after 6)
10. [test-engineer · test-agents-with-fake-llm] Agents.Tests gaps. (after 5 and 7)
11. [test-engineer · write-backend-tests] Domain, Application, Infrastructure, Api, AC7.
12. [docs-sync · update-codebase-tour] `Workflow/`, `Analysis/`, `Planning/`; architecture link.

## 7. Risks and decisions

**Risks**
- An injected sentence can itself be quoted as evidence; C# cannot tell. The user sees the quote
  at checkpoint 1 (4c).
- **Resolved**: a chunk merging sections cited its first section's page (the demo cited the
  page-2 Azure mandate as page 1). Quotes now cite the section they start in
  ([ADR 0032](../adr/0032-evidence-cites-the-section-where-the-quote-starts.md)). Chunks stored
  before `AddChunkSections` keep chunk-level pages until re-ingested.
- **Resolved**: `jsonb` checkpoints broke resume (§2); concurrent starts (§3, `409`).
- A 4b run cannot resume after 4c ships (topology 1 → 2); it fails with "start a new run".

**Decisions taken** (as recommended)
1. A finding without a verified quote is dropped, not downgraded.
2. Retry of a failed run comes later; in 4b the user starts a new run.
3. Uploads during a run are allowed (not in the snapshot); deleting the project or a document
   returns `409` while a run is Running.
4. The demo document is a fictional sample PDF under [`samples/requirements/`](../../samples/requirements/README.md).
5. One planning run at a time across all projects; parallelism lives inside the run.

## 8. ADRs written

- [ADR 0032](../adr/0032-evidence-cites-the-section-where-the-quote-starts.md) (Accepted).
  ADR 0014 stands; the second recovery query is foreseen by ADR 0026.
