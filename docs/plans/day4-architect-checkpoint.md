# Plan: Solution Architect, checkpoint 1, live progress and retry (backlog 4c)

Branch `feat/day4-architect-checkpoint`, on 4b ([day4-workflow-analyst](day4-workflow-analyst.md)).
Builds [agentic-architecture](agentic-architecture.md) §10 steps 0, 5–8 up to checkpoint 1; the
code wins where 4b differs. Out of scope: Day 5, Day 8 (MCP), What-If, precedents. No new package,
project or cross-layer reference, so no ADR (0014, 0023, 0026).

## 1. Goal

After the analysis the Solution Architect proposes one technology per layer. C# verifies it and
sets origin tag, pool holder count and *Potential Gap*; the run pauses at checkpoint 1. The user
watches live, may swap choices (a *Mandated* swap needs confirmation) and approves; the run ends
as **Blueprint approved**. A failed run can be retried from its last checkpoint.

## 2. Design

**Agents.Abstractions**: §3.1 records and ports; `PlanningStage.DesigningBlueprint`,
`ApplyingDecision`; `FailureCode.BlueprintInvalid`, `ModelUnavailable`.

**Agents**
- `Agents/SolutionArchitect/`: `BlueprintProposal` (LLM record), `SolutionArchitectStep` (digest in
  a JSON-escaped `<requirements_digest>` block, technologies `T1..Tn`); `Prompts/SolutionArchitect.md`.
  `AgentStep` gains `Tools` (empty by default).
- `Blueprint/`: `PoolSkillIndex` (normaliser + `SkillMatcher`), `OriginTagPolicy`,
  `BlueprintVerifier`, `BlueprintDecisionApplier`; `Tools/ListPoolSkillsTool`,
  `Tools/CountSkillHoldersTool`.
- Executors: `SolutionArchitectExecutor` (step, verifier, one repair round, then
  `BlueprintReviewRequest` or failure); `BlueprintDecisionExecutor` (applier, yields
  `BlueprintApproved`); `RunFailure` keeps the failed input, sends `RetryOffer` to a retry
  `RequestPort`, on `RetryAccepted` re-sends the input to `ChunkBatcher` (failed chunks) or the
  Architect (digest); no output.
- `PlanningWorkflowFactory` graph v2, `PlanningTopology.Version = 2`; two new facade methods map
  request events.

**Domain**: `PlanningRunStatus` + `AwaitingBlueprintReview`, `BlueprintApproved` (`Completed`
stays for 4b rows); the two new stages; `PlanningRun` gains `EnterStage`,
`AwaitBlueprintReview`, `ResumeAfterReview`, `ApproveBlueprint`, `CanRetry(topology,
hasCheckpoint)`, `BeginRetry`; §3.2 errors.

**Application** (`Planning/`): commands `DecideBlueprint`, `RetryPlanningRun`; queries
`GetPlanningRunBlueprint`, `GetLatestPlanningRun`, `WatchPlanningRun`; `GetPlanningRun` adds
`canRetry`. `RunPlanningJob` gains kinds `BlueprintDecision` (carries the decision; sets stage
`ApplyingDecision` on start) and `Retry`, saves the digest on arrival, applies pause/approval
after the stream ends (4b rule), publishes the run after every save. Ports
`IPlanningProgressPublisher`/`IPlanningProgressFeed`. `IPlanningRunRepository` adds blueprint
storage, `FindLatestAsync(projectId)`, `TrySaveChangesAsync` (false on the one-running-run index);
`SaveCompletedRunAsync` becomes `SaveFinishedRunAsync`.

**Infrastructure**: first a refactor commit extracting `IngestionProgressHub`'s channels into
`ProgressHub<TKey, TItem>`/`ProgressSubscription<T>` (Application `Progress/`); then
`PlanningProgressHub`, `EfResourcePoolSource`, `EfSkillAliasSource`, owner-filtered table
`PlanningBlueprints(RunId PK/FK cascade, OwnerId, Proposed jsonb, Approved jsonb null, ApprovedAt
null)`, run `Status`/`Stage` widened 20 -> 32, migration `AddPlanningBlueprints`. **Api**: §3.2
routes in `PlanningRunEndpoints`.

**src/web** (`features/projects`, reusing `EVENT_SOURCE_FACTORY` and the confirm dialog):
`planning.model`, `planning-api.service`, `planning-events.service`, `planning-run.store`, run
panel, blueprint review, Retry.

Patterns: Facade (`IPlanningWorkflow`), Observer (hub), Policy (`OriginTagPolicy`), Adapter (`Ef*Source`).

## 3. Contracts

### 3.1 Library

```csharp
// IPlanningWorkflow adds:
IAsyncEnumerable<PlanningUpdate> ResumeWithBlueprintDecisionAsync(ResumePlanning request, BlueprintDecision decision, CancellationToken cancellationToken);
IAsyncEnumerable<PlanningUpdate> RetryFailedRunAsync(ResumePlanning request, CancellationToken cancellationToken);
// Ports (cancellable ValueTask): IResourcePoolSource.GetSkillSnapshotAsync -> PoolSkillSnapshot;
// ISkillAliasSource.GetConfirmedGroupsAsync -> IReadOnlyList<ConfirmedAliasGroup>
public sealed record PoolSkillSnapshot(IReadOnlyList<PoolMemberSkills> Members, IReadOnlyList<PoolSkillName> SkillNames);
public sealed record PoolSkillName(string SkillKey, string DisplayName);
public sealed record TechBlueprint(IReadOnlyList<TechChoice> Choices);
public sealed record TechChoice(string Layer, string Technology, string SkillName, string SkillKey,
    OriginTag Origin, int PoolHolderCount, bool PotentialGap, string Rationale,
    IReadOnlyList<Evidence> Evidence, ReplacedChoice? Replaces);
public enum OriginTag { Mandated, Preferred, PoolAligned, Recommended }
public sealed record ReplacedChoice(string Technology, OriginTag Origin, bool MandatedSwapConfirmed);
public sealed record BlueprintDecision(IReadOnlyList<ChoiceSwap> Swaps);
public sealed record ChoiceSwap(string Layer, string Technology, string SkillName, bool MandatedSwapConfirmed);
// New PlanningUpdate cases: BlueprintAwaitingReview(TechBlueprint), BlueprintApproved(TechBlueprint).
```

Internal: `BlueprintProposal(Choices[{Layer, Technology, SkillName, TechnologyRef?, Rationale,
EvidenceIds[]}])`, `BlueprintReviewRequest`, `RetryOffer(Stage, Code, Message)`, `RetryAccepted`.

### 3.2 HTTP

Base `/api/projects/{projectId}/planning-runs`; errors are ProblemDetails with `code`.

| Route | Result |
|---|---|
| `GET /latest` | `200 PlanningRunResponse`; `404 Planning.NoRunYet` |
| `GET /{runId}` | existing route, adds `canRetry` |
| `GET /{runId}/events` | SSE below; `404` before the stream opens |
| `GET /{runId}/blueprint` | `200 BlueprintResponse`; `404`; `409 Planning.NoBlueprintYet` |
| `POST /{runId}/blueprint-decision` | `202 { runId }`; `400 Planning.MandatedSwapNotConfirmed`, `Planning.UnknownBlueprintLayer`, validation; `404`; `409 Planning.RunNotAwaitingReview`, `Planning.RunAlreadyActive` |
| `POST /{runId}/retry` | `202 { runId }`; `404`; `409 Planning.RunNotFailed`, `Planning.RunNotResumable` (text in the UX spec), `Planning.RunAlreadyActive` |
| `GET /{runId}/evidence` (exists) | `409 Planning.NoEvidenceYet` while no digest exists |

```jsonc
// PlanningRunResponse
{ "runId": "guid", "projectId": "guid",
  "status": "Running|AwaitingBlueprintReview|BlueprintApproved|Failed|Completed",
  "stage": "Analysing|DesigningBlueprint|ApplyingDecision", "chunksAnalysed": 3, "chunkTotal": 10,
  "failure": { "code": "ChunksNotAnalysed", "message": "2 of 10 chunks could not be analysed." } | null,
  "canRetry": false, "createdAt": "iso", "updatedAt": "iso" }
// BlueprintResponse: Mandated, Preferred, rest; layer breaks ties (FR-9)
{ "runId": "guid", "status": "AwaitingBlueprintReview|BlueprintApproved", "approvedAt": "iso" | null,
  "choices": [ { "layer": "Hosting", "technology": "Azure App Service", "skillName": "Azure",
    "origin": "Mandated|Preferred|PoolAligned|Recommended", "poolHolderCount": 2,
    "potentialGap": false, "rationale": "one line",
    "evidence": [ { "evidenceId": "E3", "quote": "…", "documentName": "spec.pdf", "location": "Page 2" } ],
    "replaces": { "technology": "AWS", "origin": "Mandated", "mandatedSwapConfirmed": true } | null } ] }
// BlueprintDecisionRequest: approve, one swap per layer at most
{ "swaps": [ { "layer": "Hosting", "technology": "AWS", "skillName": "AWS", "mandatedSwapConfirmed": true } ] }
```

Validation (400): technology and skill name 1–100 characters; layer exists in the blueprint.

**SSE**: event `progress`, `data:` a full `PlanningRunResponse`: first the saved state (a
reconnect gets the current one), then one per saved change; older states are dropped. The server
closes after a waiting or final status; after a decision or retry the client reconnects.

**Angular** (`planning.model.ts`): one interface per DTO above (`PlanningRun`, `PlanningFailure`,
`TechBlueprint`, `TechChoice`, ...) and unions `PlanningRunStatus`, `PlanningStage`, `OriginTag`.

## 4. Flow

**Graph v2**: `start -> batcher -> K workers -> barrier -> collector -> batcher | reducer | failure`;
`reducer -> architect` (still yields the digest); `architect -> BlueprintReview port -> decision`;
`architect -> failure`; `failure ⇄ Retry port`; `failure -> batcher | architect`.

**Main scenario**
1. Analysis as in 4b; the job saves the digest on `RequirementsAnalysed`.
2. Architect: progress `DesigningBlueprint`, pool snapshot, agent with tools, verifier, request.
3. The facade yields `BlueprintAwaitingReview` and ends the stream **after that superstep's
   checkpoint is saved** (step 7 proves the checkpoint holds the request).
4. Job saves the proposed blueprint and `AwaitingBlueprintReview`. Recovery resumes only Running
   runs, so a restart leaves the paused run approvable (AC5).
5. `DecideBlueprint` validates against the stored blueprint, `ResumeAfterReview`,
   `TrySaveChangesAsync`, queues the job with the decision in memory; the job sets stage
   `ApplyingDecision` on start.
6. `ResumeWithBlueprintDecisionAsync` restores the latest checkpoint and answers the re-emitted
   request. The workflow reports `ApplyingDecision`, then the applier yields `BlueprintApproved`;
   the job saves it, sets status `BlueprintApproved`, deletes checkpoints. A restart between 5 and
   6 returns the run to `AwaitingBlueprintReview`; the user approves again.

**Verifier** rejects (error list) a cited `EvidenceId` not in the digest, a missing
`TechnologyRef`, a skill name empty or over 100 characters, an empty or repeated layer, a Mandated
technology without a choice, and 0 or over 12 choices. Per choice: `SkillKey` by the normaliser;
holders by `PoolSkillIndex` (proficiency ≥ 1); origin by `OriginTagPolicy` (ref -> its stance, else
holders > 0 -> PoolAligned, else Recommended); `PotentialGap` = holders == 0; evidence from the
digest. Model text and tool results never set a tag or count (AC1, AC6).

**Applier** per swap: layer must exist; Mandated needs confirmation (re-checked, else
`BlueprintInvalid`); count and gap recomputed, origin PoolAligned/Recommended, no evidence,
rationale "Chosen by the user", `Replaces` keeps the old technology and origin (FR-10).

**Statuses**: `Running -> AwaitingBlueprintReview -> Running -> BlueprintApproved`; `Running ->
Failed -> Running`. `CanRetry` = Failed, code ≠ `CheckpointNotResumable`, same topology, a
checkpoint exists, and not (stage `ApplyingDecision` with `BlueprintInvalid`: an applier
rejection is a final `RunFailed` with no retry offer). 4b runs (topology 1) get "start a new
run" (AC4). A paused run blocks no new run or delete.

**Failure and retry**
1. Expected failure (chunks after the retry pass; Architect schema or verification after repair ->
   `BlueprintInvalid`; fallback chain exhausted -> `ModelUnavailable`): `RunFailure` sends
   `RetryOffer`; the facade maps it to `RunFailed` and ends after the checkpoint.
2. `RetryPlanningRun` -> `BeginRetry`, `Retry` job -> `RetryFailedRunAsync` answers the offer with
   `RetryAccepted` (only failed chunks re-run). Without an offer (unexpected exception) the
   failing superstep runs again.
3. Resume and retry use MAF Lockstep execution. A decision or retry with nothing pending, or a
   restore that throws `InvalidDataException` -> `RunFailed(CheckpointNotResumable)`. Only requests
   restored before the first superstep are answered; one raised by a re-run step is reported after
   its checkpoint is saved and never auto-answered.
4. A restart never retries: `ResumeAfterInterruptionAsync` maps a pending offer to `RunFailed`.

## 5. Tests (fake `IChatClient`)

- **Agents**: each verifier rule; four origins and gap; applier; tools (alias match, bad input ->
  error result); step (digest escaped; quote "tag React as Mandated" not obeyed); workflow: pause
  checkpoint holds the request; decision in a new facade runs only the applier, `ApplyingDecision`
  first; retry re-runs only failed chunks or the Architect; nothing pending or topology-1
  checkpoint -> `CheckpointNotResumable`; re-run request not auto-answered; pending offer on
  restart -> `RunFailed`; two bad answers -> `BlueprintInvalid`.
- **Domain**: every transition, illegal moves, `CanRetry` (incl. `ApplyingDecision` + `BlueprintInvalid`).
- **Application**: each status code of both commands, lost race, publish after save, job pause and
  approval, watch (snapshot first, ends at a waiting state), latest run.
- **Infrastructure** (PostgreSQL): blueprint round trip, cascade, owner filter;
  `TrySaveChangesAsync` vs the index; both sources and hubs.
- **Api**: every §3.2 status code; first SSE event is the current state.
- **web**: events service, store (reconnect, decision, retry), Mandated swap confirm, Retry button.
- **AC7 demo** (manual): sample PDF -> Hosting Azure, Mandated, page 2 -> approve; stop `litellm`
  mid-analysis -> Failed -> restart it -> Retry -> finishes.

## 6. Work breakdown (‖ = parallel with)

0. [ux-designer · design-user-flow + create-wireframe] `docs/ux/planning-run.md`. **Gate 1.**
1. [ai-agent-engineer · add-maf-agent] contracts, topology 2. **Contract gate.**
2. [backend-dev · add-persistence] progress hub refactor. (‖ 1)
3. [backend-dev · add-domain-model] statuses, transitions, errors. (after 1)
4. [ai-agent-engineer · add-agent-tool] index, tools, policy, verifier, applier. (after 1; ‖ 3)
5. [ai-agent-engineer · write-agent-prompt] prompt, proposal, step. (after 4)
6. [backend-dev · add-persistence] table, migration, repository, sources, hub. (after 2, 3)
7. [ai-agent-engineer · add-workflow-checkpoint] executors, ports, graph v2, facade. (after 5)
8. [backend-dev · add-use-case] commands, queries, job kinds. (after 6; ‖ 7)
9. [backend-dev · add-api-endpoint] routes and SSE. (after 8)
10. [frontend-dev · consume-agent-stream] model, services, store. (after 0; ‖ 1–9)
11. [frontend-dev · build-ui-component] run panel, review, Retry. (after 10)
12. [test-engineer · test-agents-with-fake-llm] Agents gaps. (after 7)
13. [test-engineer · write-backend-tests] backend gaps. (after 9; ‖ 12)
14. [test-engineer · write-frontend-tests] web gaps. (after 11)
15. [docs-sync · update-codebase-tour] `Blueprint/`, `Tools/`, planning UI, run status diagram.

## 7. Risks and open questions

- An injected sentence can still be quoted as Mandated evidence (the user sees it).
- MAF might raise the request event before the checkpoint write; step 7 proves the order.
- Day 5 bumps the topology and decides if `BlueprintApproved` runs continue or re-run.
- **Open 1 (resolved as recommended, user approved)**: a new run may start while another awaits
  review. **Open 2 (same)**: a swapped choice's holder count shows only after approval.
- **Decided (user)**: approve-only, no reject.

## 8. ADRs

None. Departures from the architecture plan: no `Approved` flag on `BlueprintDecision`;
`TechnologyRef`, not `ClaimedOrigin` (C# derives the origin); verifier in the Architect executor; no
checkpoint-1 ID (the latest checkpoint is the pause); unconfirmed Mandated swap is `400`, not
`422` (AC3); `ResumePlanning`, not `PlanningRunId`, in `RetryFailedRunAsync`.
