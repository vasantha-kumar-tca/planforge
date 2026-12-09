# End-to-end flow: from an empty project to a deck

This guide follows one user through ReqMapper in the order they meet each step. For each step it
names the UI trigger, the endpoint, the use case handler, the ports it uses, what is saved, and who
decides: an agent proposes, C# decides ([ADR 0014](../adr/0014-deterministic-planning-workflow-with-csharp-allocation.md),
golden rule 3). The layers and the workflow graph are in [architecture.md](../architecture.md); this
guide links there instead of repeating them. Part 2 lists every endpoint.

## How to read a step

- **Sync**: the request runs the use case and answers. On-demand agent facades (`ISwapSuggester`,
  `IBlueprintAdvisor`, `IWhatIfParser`, `IAllocationReviewer`, `IRiskReviewer`,
  `ISkillAliasSuggester`, `IDeckGenerator`) are called inside the request
  ([ADR 0023](../adr/0023-application-calls-on-demand-library-facades.md)).
- **Queued**: the request saves a row, puts a job on an in-process channel and answers `202`. A
  hosted worker runs it: `IngestionWorker` for documents, `PlanningJobWorker` for planning.
- **SSE**: `GET .../events` streams server-sent events. A stream sends nothing the database does
  not already hold, except live agent text and external tool calls.
- **Errors**: a use case returns a `Result`; [ResultHttpMapping](../../src/App/ReqMapper.Api/Http/ResultHttpMapping.cs)
  turns it into RFC 7807 ProblemDetails, and the first error decides the status. Validation becomes
  `400` with field errors and no `code`. Every other problem carries a `code` extension, such as
  `SwapSuggestions.LlmUnavailable`: `BadRequest` is also `400`, a missing or other owner's row is
  `404` ([ADR 0012](../adr/0012-single-user-v1-with-ownership-seam.md)), a wrong state is `409`, a
  file over the size limit is `413`, input that is well formed but cannot be used is `422`, and an
  agent that cannot answer is `503`.
- **Model profiles**: `Fast` (`planner-fast`) and `Reasoning` (`planner-reasoning`) in
  [appsettings.json](../../src/App/ReqMapper.Api/appsettings.json). SolutionArchitect,
  TaskDecomposer, ResourceMatcher and GapRiskReviewer use `Reasoning`, then `Fast`. Every other
  agent uses the default chain, `Fast`, then `Reasoning`. See [LLM endpoints](../architecture.md#llm-endpoints).

## The whole run in one picture

```mermaid
sequenceDiagram
    actor U as User
    participant W as Angular
    participant A as Api + Application
    participant DB as PostgreSQL
    participant J as PlanningJobWorker
    participant F as Planning workflow (library)
    participant L as LLM

    U->>W: Start planning (PlanningRunPanel)
    W->>A: POST /planning-runs
    A->>DB: PlanningRun (Running)
    A-->>W: 202 { runId }
    W->>A: GET /planning-runs/{runId}/events (SSE)
    A->>J: PlanningJob(Start)
    J->>F: StartAsync
    F->>L: IntakeChecker (Fast)
    alt not a build request
        F-->>J: ClarificationRequested
        J->>DB: NeedsClarification + questions
    else build request
        F->>L: RequirementsAnalyst x K chunks (Fast)
        F->>F: EvidenceReducer (C#)
        F->>L: SolutionArchitect (Reasoning) + pool tools
        F->>F: BlueprintVerifier (C#)
        F-->>J: BlueprintAwaitingReview (checkpoint 1)
        J->>DB: AwaitingBlueprintReview + proposed blueprint + checkpoint
    end
    A-->>W: progress / agent-text / external-call events
    U->>W: Ask for swaps or give feedback (optional)
    W->>A: POST /blueprint/swap-suggestions or /blueprint/discussion
    A->>L: SwapSuggester or BlueprintAdvisor (Fast), nothing saved
    U->>W: Approve
    W->>A: POST /blueprint-decision { swaps }
    A->>DB: run back to Running
    A->>J: PlanningJob(BlueprintDecision)
    J->>F: ResumeWithBlueprintDecisionAsync
    F->>F: BlueprintDecisionApplier (C#)
    F->>L: TaskDecomposer (Reasoning) + hierarchy tools
    F->>F: PlanHierarchyVerifier (C#)
    F->>F: CapacityAllocator via IPlanAllocator (C#, no model)
    F-->>J: PlanProposed
    J->>J: PlanRiskFinder (C#), RiskReviewer (Reasoning) if findings
    J->>DB: plan version 1, run PlanReady, checkpoints deleted
    A-->>W: progress (PlanReady)
    W->>A: GET /plan-versions/latest
```

## Part 1: the journey

### 0. Set up the resource pool and skills (before any run)

The run reads the pool at three points: the Solution Architect counts skill holders, the
decision step re-reads it, and the allocator reads availability.

- **UI**: [ResourcePoolPage](../../src/web/src/app/features/resource-pool/pages/resource-pool-page/resource-pool-page.component.ts)
  with [resource-pool.store.ts](../../src/web/src/app/features/resource-pool/data-access/resource-pool.store.ts);
  [SkillsPage](../../src/web/src/app/features/resource-pool/pages/skills-page/skills-page.component.ts)
  with [skill-alias.store.ts](../../src/web/src/app/features/resource-pool/data-access/skill-alias.store.ts).
- **Members** (sync, deterministic): `POST /api/resource-pool/members` → `AddTeamMemberHandler`,
  in `AddTeamMemberRequest(Name, WeeklyCapacityHours?, Skills[])`, out `TeamMemberResponse(Id, Name,
  WeeklyCapacityHours, Skills)`. Saves a `TeamMember` row. Capacity defaults to
  `PlanningPolicy:DefaultWeeklyCapacityHours` (40) and is capped at `MaximumWeeklyCapacityHours`
  (60). `GET /member-rules` sends those limits to the form. Validation failures are
  `ResourcePool.*` codes. The full request path is in
  [Request flow: the Resource Pool](../architecture.md#request-flow-the-resource-pool).
- **Skill aliases**: `GET /skills` lists pool skills with holder counts (`ISkillHolderCounter`, C#).
  `POST /skill-alias-groups/suggestions` → `SuggestSkillAliasesHandler` calls the
  **SkillAliasSuggester** agent (Fast, no tools) and saves its groups as *suggested*. Only a group
  the user confirms (`POST /skill-alias-groups/{groupId}/confirm`) counts for matching
  ([ADR 0013](../adr/0013-confirmed-skill-aliases-for-matching.md),
  [ADR 0024](../adr/0024-serialise-confirmed-alias-group-changes-per-owner.md)). No model:
  `503 SkillAliases.LlmNotConfigured` or `SkillAliases.LlmUnavailable`; an unusable answer is
  `SkillAliases.InvalidModelResponse`.
- **Settings**: [SettingsPage](../../src/web/src/app/features/settings/pages/settings-page/settings-page.component.ts)
  shows `GET /api/integrations/llm-endpoints` (the startup probe's cached result) and
  `GET /api/integrations/external-tools` (configured MCP servers,
  [ADR 0015](../adr/0015-external-mcp-tools-through-a-host-port.md)).

### 1. Create a project

- **UI**: [ProjectsPage](../../src/web/src/app/features/projects/pages/projects-page/projects-page.component.ts)
  with [project-form.store.ts](../../src/web/src/app/features/projects/data-access/project-form.store.ts).
- **Endpoint** (sync, deterministic): `POST /api/projects` → `CreateProjectHandler`. In:
  `ProjectRequest(Name, DurationWeeks)`. Out: `201 ProjectDetailResponse(Id, Name, DurationWeeks,
  CreatedAt, UpdatedAt, Documents)`. `GET /api/projects/rules` sends the name and duration limits to
  the form.
- **Saved**: a `Project` row with the current `OwnerId`. `DurationWeeks` later becomes the plan's
  `ProjectWeeks`.
- **Failures**: `400` with `Projects.NameRequired`, `NameTooLong`, `DurationWeeksRequired` or
  `DurationWeeksOutOfRange`.

### 2. Upload a requirements document

- **UI**: [DocumentsTabPage](../../src/web/src/app/features/projects/pages/documents-tab-page/documents-tab-page.component.ts)
  with [document-intake.store.ts](../../src/web/src/app/features/projects/data-access/document-intake.store.ts)
  and [document-live-progress.store.ts](../../src/web/src/app/features/projects/data-access/document-live-progress.store.ts).
- **Upload** (queued): `POST /api/projects/{projectId}/documents?fileName=` with the raw body. The
  endpoint sets the body limit to `Ingestion:MaxFileBytes` + 1 (100 MB).
  [UploadRequirementsDocumentHandler](../../src/App/ReqMapper.Application/Services/Documents/UploadRequirementsDocumentHandler.cs)
  streams the file to `IDocumentFileStore` (`LocalDocumentFileStore`), saves a `RequirementsDocument`
  row as `Queued`, and schedules an `IngestionJob`. Out: `202 DocumentResponse(Id, ProjectId, FileName,
  Source, Format, SizeBytes, Status, ProcessingAttempts, ChunkCount, Failure, CreatedAt,
  UpdatedAt)`. No file name means pasted text. A file that is too large or empty leaves no row and
  no file: `413 Documents.TooLarge`, and `400 Documents.Empty` (a validation problem on the content).
- **Extraction** (worker, deterministic): `IngestionWorker` calls
  [ProcessRequirementsDocumentHandler](../../src/App/ReqMapper.Application/Services/Documents/ProcessRequirementsDocumentHandler.cs):
  `Checking` (content signature picks the extractor: PDF, Word, PowerPoint, Markdown, plain text),
  `Extracting` (text cut into structure-aware chunks, saved in batches), `Chunking`, then `Ready`
  with `ChunkCount`. Each status is saved before it is published.
- **Live progress** (SSE): `GET .../documents/{documentId}/events`, event `progress` with
  `DocumentProgressEvent(DocumentId, Status, Percent, ChunkCount, Failure)`.
- **Failures**: an unreadable file ends `Failed` with a reason the user can act on
  (`Documents.EncryptedPdf`, `ScannedPdf`, `LegacyOfficeFile`, `DamagedFile`, `NoText`,
  `TooManyChunks`, and so on). On restart `IngestionRecoveryService` re-queues unfinished documents,
  up to `Ingestion:MaxProcessingAttempts` (3). Details:
  [Document ingestion](../architecture.md#document-ingestion),
  [ADR 0011](../adr/0011-large-document-ingestion-pipeline.md),
  [ADR 0026](../adr/0026-ingestion-job-state-on-the-document-row.md).

### 3. Start a planning run

- **UI**: [PlanningRunPanel](../../src/web/src/app/features/projects/components/planning-run-panel/planning-run-panel.component.ts)
  with [planning-run.store.ts](../../src/web/src/app/features/projects/data-access/planning-run.store.ts)
  and [planning-events.service.ts](../../src/web/src/app/features/projects/data-access/planning-events.service.ts).
- **Endpoint** (queued): `POST /api/projects/{projectId}/planning-runs` →
  [StartPlanningRunHandler](../../src/App/ReqMapper.Application/Services/Planning/StartPlanningRunHandler.cs).
  It captures the project's `Ready` documents, calls `PlanningRun.Start` with the workflow's
  `TopologyVersion`, saves the run as `Running`, and schedules `PlanningJob(runId, ownerId, Start)`
  on `ChannelPlanningJobScheduler`. Out: `202 StartPlanningRunResponse(RunId)`. Failures:
  `409 Planning.RunAlreadyActive`; `422 Planning.NoReadyDocuments` when no document is `Ready`.
- **Worker**: `PlanningJobWorker` calls
  [RunPlanningJobHandler](../../src/App/ReqMapper.Application/Services/Planning/RunPlanningJobHandler.cs),
  which opens `IPlanningWorkflow.StartAsync` and applies each `PlanningUpdate` to the run: stage
  progress, warnings, the requirements digest, failure.
- **Live progress** (SSE): `GET .../planning-runs/{runId}/events` →
  `WatchPlanningRunHandler`. Events: `progress` (a full `PlanningRunResponse`: `RunId`, `ProjectId`, `Status`,
  `Stage`, `ChunksAnalysed`, `ChunkTotal`, `Failure`, `CanRetry`, `CreatedAt`, `UpdatedAt`,
  `Warnings`, `Clarification`), `agent-text` (live
  model text, never saved) and `external-call` (MCP calls,
  [ADR 0047](../adr/0047-external-tool-calls-stream-live-and-usage-is-stored-with-results.md)).
  `GET /latest` and `GET /{runId}` return the same snapshot for a reload.

#### 3a. Intake check

- **Agent**: **IntakeChecker** (Fast, no tools) in
  [IntakeCheckExecutor](../../src/Agents/ReqMapper.Agents/Workflow/Executors/IntakeCheckExecutor.cs),
  the first workflow step ([ADR 0053](../adr/0053-intake-scope-check-as-first-workflow-stage.md)).
  C# (`IntakeVerdictPolicy`) decides whether the verdict stands.
- **Outcome**: not a build request → the run ends `NeedsClarification` with a summary and questions,
  shown by [ClarificationPanel](../../src/web/src/app/features/projects/components/clarification-panel/clarification-panel.component.ts).
  The user edits the documents and starts a new run.

#### 3b. Requirements analysis

- **Agents**: `ChunkBatcher` pages chunks through `IRequirementsDocumentSource`
  (`EfRequirementsDocumentSource`) and fans out to K **RequirementsAnalyst** workers (Fast, no
  tools, `MapParallelism`). `EvidenceCollector` fans in. `EvidenceReducer` (C#) merges the evidence,
  and `QuoteVerifier` keeps only quotes found in the chunk text.
- **Saved**: the requirements digest on the run. `GET .../planning-runs/{runId}/evidence` returns it
  as `RequirementsDigestResponse` (`409 Planning.NoEvidenceYet` before then).

#### 3c. Solution Architect blueprint

- **Agent**: **SolutionArchitect** (Reasoning, tool calling) in
  [SolutionArchitectExecutor](../../src/Agents/ReqMapper.Agents/Workflow/Executors/SolutionArchitectExecutor.cs).
  Tools: [ListPoolSkillsTool](../../src/Agents/ReqMapper.Agents/Tools/ListPoolSkillsTool.cs),
  [CountSkillHoldersTool](../../src/Agents/ReqMapper.Agents/Tools/CountSkillHoldersTool.cs), plus
  configured MCP tools through `IExternalToolSource`.
- **C# decides**: [BlueprintVerifier](../../src/Agents/ReqMapper.Agents/Blueprint/BlueprintVerifier.cs)
  checks the answer and [OriginTagPolicy](../../src/Agents/ReqMapper.Agents/Blueprint/OriginTagPolicy.cs)
  sets each layer's origin (mandated or team skill), holder count and potential gap. A failed check
  gets one repair round; a second failure fails the run with `BlueprintInvalid`.
- **Checkpoint 1**: the workflow stops at the review port. `RunPlanningJobHandler` sets the run to
  `AwaitingBlueprintReview` and stores the proposed blueprint. The MAF checkpoint goes to
  `IPlanningCheckpointStore` (`EfPlanningCheckpointStore`).

### 4. Review the blueprint (checkpoint 1)

- **UI**: [BlueprintTabPage](../../src/web/src/app/features/projects/pages/blueprint-tab-page/blueprint-tab-page.component.ts)
  with [blueprint-review.store.ts](../../src/web/src/app/features/projects/data-access/blueprint-review.store.ts).
- **Read**: `GET .../planning-runs/{runId}/blueprint` →
  [GetPlanningRunBlueprintHandler](../../src/App/ReqMapper.Application/Services/Planning/GetPlanningRunBlueprintHandler.cs).
  Out: `BlueprintResponse(RunId, Status, ApprovedAt, Choices[Layer, Technology, SkillName, Origin,
  PoolHolderCount, ...], ExternalTools, CitedPages, DiscussionLimits)`. `DiscussionLimits(MaxTurns,
  MaxMessageCharacters)` is present only while the run is `AwaitingBlueprintReview`, so the client
  knows the limits before the first turn.

#### 4a. Swap suggestions for one layer

- **UI**: [SwapFlow](../../src/web/src/app/features/projects/components/swap-flow/swap-flow.component.ts),
  [SwapSuggestionChat](../../src/web/src/app/features/projects/components/swap-suggestion-chat/swap-suggestion-chat.component.ts),
  [swap-suggestions.store.ts](../../src/web/src/app/features/projects/data-access/swap-suggestions.store.ts).
- **Endpoint** (sync, saves nothing): `POST .../blueprint/swap-suggestions` →
  [SuggestSwapsHandler](../../src/App/ReqMapper.Application/Services/SwapSuggestions/SuggestSwapsHandler.cs).
  In: `SwapSuggestionsRequest(Layer, Message, EarlierTurns[])`; the client holds the chat
  ([ADR 0054](../adr/0054-swap-suggestions-from-an-on-demand-agent-with-a-client-held-conversation.md)).
  Out: `SwapSuggestionsResponse(Suggestions[Technology, SkillName, Reason, PoolHolderCount],
  RemainingTurns, MaxMessageCharacters)`.
- **Agent**: **SwapSuggester** (Fast, no tools) proposes; the library cleans the answer and counts
  pool holders in C#.
- **Limits** (`SwapChat:MaxTurns` 6, `MaxMessageCharacters` 500): `400 SwapSuggestions.MessageTooLong`
  or `TooManyTurns`. State: `409 Planning.RunNotAwaitingReview`, `Planning.NoBlueprintYet`; unknown
  layer `Planning.UnknownBlueprintLayer`. No model: `503 SwapSuggestions.LlmNotConfigured` or
  `LlmUnavailable`; a bad answer is `SwapSuggestions.InvalidModelResponse`.

#### 4b. "Give feedback": the blueprint discussion

- **UI**: [BlueprintDiscussionDialog](../../src/web/src/app/features/projects/components/blueprint-discussion-dialog/blueprint-discussion-dialog.component.ts)
  with [blueprint-discussion.store.ts](../../src/web/src/app/features/projects/data-access/blueprint-discussion.store.ts).
- **Endpoint** (sync, saves nothing): `POST .../blueprint/discussion` →
  [DiscussBlueprintHandler](../../src/App/ReqMapper.Application/Services/BlueprintDiscussion/DiscussBlueprintHandler.cs).
  In: `BlueprintDiscussionRequest(Message, PendingSwaps[Layer, Technology, SkillName],
  EarlierTurns[Message, Answer, ProposedChanges])`. Out: `BlueprintDiscussionResponse(Answer,
  ProposedChanges[Layer, CurrentTechnology, Technology, SkillName, Reason, PoolHolderCount,
  OriginIfAccepted, PotentialGap], MandatedLayersLeftOut, RemainingTurns, MaxMessageCharacters)`.
- **Agent**: **BlueprintAdvisor** (Fast, no tools). The library computes holder counts, tags and
  gaps; an accepted change becomes a client-side pending swap
  ([ADR 0055](../adr/0055-blueprint-discussion-through-an-advisor-agent-whose-changes-become-swaps.md)).
- **Limits** (`BlueprintChat:MaxTurns` 8, `MaxMessageCharacters` 500): `400
  BlueprintDiscussion.MessageEmpty`, `MessageTooLong`, `TooManyTurns`, `EarlierTurnInvalid`,
  `PendingSwapInvalid`. No model: `503 BlueprintDiscussion.LlmNotConfigured` or `LlmUnavailable`;
  `BlueprintDiscussion.InvalidModelResponse`.

#### 4c. Approve

- **Endpoint** (queued): `POST .../planning-runs/{runId}/blueprint-decision` →
  [DecideBlueprintHandler](../../src/App/ReqMapper.Application/Services/Planning/DecideBlueprintHandler.cs).
  In: `BlueprintDecisionRequest(Swaps[Layer, Technology, SkillName, MandatedSwapConfirmed])`. Out:
  `202 PlanningRunAccepted(RunId)`.
- **C# decides**: the run must be `AwaitingBlueprintReview` and have a blueprint. An unknown layer is
  `Planning.UnknownBlueprintLayer`. Swapping a mandated layer without `MandatedSwapConfirmed` is
  `Planning.MandatedSwapNotConfirmed`. The run returns to `Running` and a
  `PlanningJob(BlueprintDecision)` is queued. The decision is held only in
  memory, in the queued job. After an app restart, recovery queues a `Resume` if the run has a
  checkpoint, otherwise a `Start`. If the decision was not yet checkpointed, the workflow is expected to stop at
  the review again and the user approves again (not covered by a test; see
  [Failure, retry and resume](#failure-retry-and-resume)).
- **Worker**: `ResumeWithBlueprintDecisionAsync` restores checkpoint 1.
  [BlueprintDecisionApplier](../../src/Agents/ReqMapper.Agents/Blueprint/BlueprintDecisionApplier.cs)
  re-reads the pool, applies the swaps and re-tags them. The approved blueprint is stored on the run
  (the `BlueprintApproved` `PlanningUpdate`; a legacy run status has the same name).

### 5. Task decomposition

- **Agent**: **TaskDecomposer** (Reasoning, tool calling) in
  [TaskDecomposerExecutor](../../src/Agents/ReqMapper.Agents/Workflow/Executors/TaskDecomposerExecutor.cs).
  Tools: [ListSkillVocabularyTool](../../src/Agents/ReqMapper.Agents/Tools/ListSkillVocabularyTool.cs),
  [ValidatePlanHierarchyTool](../../src/Agents/ReqMapper.Agents/Tools/ValidatePlanHierarchyTool.cs).
- **C# decides**: `PlanHierarchyVerifier` checks the epic, story and task tree, the skill names and
  the hours (at most `Planning:Allocation:MaxTaskHours`, 400). One repair round, then the run fails
  with `TasksInvalid`. Owners and roll-ups are derived in C#:
  [Plan hierarchy](../architecture.md#plan-hierarchy),
  [ADR 0040](../adr/0040-plan-hierarchy-checked-in-csharp-with-derived-owners-and-rollups.md).

### 6. Resource allocation within capacity

- **No model**: [CapacityAllocatorExecutor](../../src/Agents/ReqMapper.Agents/Workflow/Executors/CapacityAllocatorExecutor.cs)
  reads availability through `IResourcePoolSource` (`EfResourcePoolSource`) and calls `IPlanAllocator`
  ([PlanAllocator](../../src/Agents/ReqMapper.Agents/Allocation/PlanAllocator.cs),
  [CapacityAllocator](../../src/Agents/ReqMapper.Agents/Allocation/CapacityAllocator.cs),
  [StoryOwnerSelector](../../src/Agents/ReqMapper.Agents/Allocation/StoryOwnerSelector.cs)) with the
  policy from `Planning:Allocation`: `CapacityCeiling` 0.8, `MinimumSplitHours` 4. Skill matching
  uses confirmed aliases only. The result is a `PlanProposal`.

### 7. Gaps and risks

- **C# finds**: `RunPlanningJobHandler` runs `PlanRiskFinder` (`IPlanRiskAnalyzer`,
  [PlanRiskAnalyzer](../../src/Agents/ReqMapper.Agents/Risk/PlanRiskAnalyzer.cs)) on the proposal:
  unassignable tasks, overloaded members, bus factor, bottlenecks.
- **Agent explains**: if there are findings, the run enters the `ReviewingRisks` stage (its status stays `Running`) and
  **GapRiskReviewer** (Reasoning, may use MCP tools) explains them through `IRiskReviewer`
  ([RiskReviewer](../../src/Agents/ReqMapper.Agents/Risk/RiskReviewer.cs),
  [RiskReviewVerifier](../../src/Agents/ReqMapper.Agents/Risk/RiskReviewVerifier.cs)). The reviewer
  never changes a finding.
- **Saved in one transaction**: the run set to `PlanReady`, plan version 1 (content plus risk review), and the
  deletion of the run's checkpoints. Details:
  [Gaps and risks](../architecture.md#gaps-and-risks-found-on-read-explained-by-the-reviewer),
  [ADR 0042](../adr/0042-gap-risk-findings-on-read-and-reviewer-facade.md).

### 8. Plan ready: views, changes, review

- **UI**: [PlanTabPage](../../src/web/src/app/features/projects/pages/plan-tab-page/plan-tab-page.component.ts)
  with [plan.store.ts](../../src/web/src/app/features/projects/data-access/plan.store.ts),
  [plan-versions.store.ts](../../src/web/src/app/features/projects/data-access/plan-versions.store.ts)
  and [plan-risks.store.ts](../../src/web/src/app/features/projects/data-access/plan-risks.store.ts).
- **Views** (sync, deterministic): `GET .../plan-versions/latest` or `/{versionId}` with filters `q`,
  `assignee`, `layer`, `status` → `PlanVersionResponse` built by `PlanVersionPresenter`, which also
  computes the risk findings on read. `GET /` lists versions; `GET /compare?from&to` diffs two.
  [Plan views](../architecture.md#plan-views-filters-and-charts).
- **Manual changes** (sync, each makes a new version, `201 PlanVersionResponse`): `estimate-changes`,
  `pin-changes`, `suggestions/{suggestionId}/apply`, `restore`. `NextPlanVersionWriter` reruns
  `IPlanAllocator` and `PlanRiskFinder` in C#. Only the current version changes
  (`409 Plans.VersionStale`).
- **What-if** ([what-if-flow.ts](../../src/web/src/app/features/projects/pages/plan-tab-page/what-if-flow.ts),
  [what-if.store.ts](../../src/web/src/app/features/projects/data-access/what-if.store.ts)):
  `POST .../what-if/parse` sends a sentence to **WhatIfParser** (Fast, no tools); C#
  (`WhatIfChangeChecker`, `WhatIfImpactCalculator` with `IPlanAllocator`) checks the changes and
  previews the impact. `POST /check` re-checks changes the client edited. Both save nothing.
  `POST /apply` writes the next version, or answers `400 WhatIf.ChangesRejected` with the rejected
  changes. No model: `503 WhatIf.LlmNotConfigured` or `LlmUnavailable`
  ([ADR 0044](../adr/0044-what-if-changes-parsed-by-a-facade-checked-and-applied-in-csharp.md)).
- **Resource Matcher review**
  ([plan-commentary.store.ts](../../src/web/src/app/features/projects/data-access/plan-commentary.store.ts)):
  `POST .../{versionId}/commentary` → `ReviewPlanVersionHandler` → `IAllocationReviewer`.
  **ResourceMatcher** (Reasoning) explains assignments and proposes pins, using
  [CheckAllocationAdjustmentTool](../../src/Agents/ReqMapper.Agents/Tools/CheckAllocationAdjustmentTool.cs).
  [AllocationSuggestionChecker](../../src/Agents/ReqMapper.Agents/Allocation/AllocationSuggestionChecker.cs)
  and [AllocationCommentaryVerifier](../../src/Agents/ReqMapper.Agents/Allocation/AllocationCommentaryVerifier.cs)
  keep only checked suggestions. The text streams on `GET .../commentary/events` (SSE `agent-text`).
  Out: `PlanCommentaryResponse(VersionId, Status, Explanations, Suggestions, Rejected)`. No model:
  `503 Plans.CommentaryLlmNotConfigured` or `CommentaryLlmUnavailable`
  ([Resource Matcher review](../architecture.md#resource-matcher-review-on-demand-per-plan-version),
  [ADR 0039](../adr/0039-resource-matcher-reviews-each-plan-version-on-demand.md)).
- **Risk review again**: `POST .../{versionId}/risk-review` → `ReviewPlanRisksHandler` reruns the
  GapRiskReviewer for a version. Out: `PlanRisksResponse(VersionId, ReviewStatus, Policy, Summary, Unassignable,
  Overloaded, BusFactor, Bottlenecks, ExternalTools, CitedPages)`. No model:
  `503 Plans.RiskReviewLlmNotConfigured` or `RiskReviewLlmUnavailable`.

### 9. Export the deck

- **UI**: [deck-export-flow.ts](../../src/web/src/app/features/projects/pages/plan-tab-page/deck-export-flow.ts).
- **Endpoint** (sync, file download): `GET .../plan-versions/{versionId}/deck?tone=executive|technical`
  → [ExportPlanDeckHandler](../../src/App/ReqMapper.Application/Services/Plans/ExportPlanDeckHandler.cs)
  → `IDeckGenerator` (Presentation add-on). The figures come from the same `PlanVersionPresenter`
  as the plan view. C# plans the slides (`DeckPlanner.Plan`); the **Presentation** agent (Fast)
  writes prose only. `DeckNarrativeVerifier` rejects prose with wrong figures, and then the whole
  narrative falls back to fixed text, as it does when the model is missing, fails or answers badly.
  A section the agent omits also gets fixed text, even when the header says `Agent`. The response
  header `ReqMapper-Deck-Narrative` says `Agent` or `Fallback`. Rendering is OpenXML in C# ([ADR 0051](../adr/0051-deck-rendering-with-openxml-in-the-presentation-add-on.md)).
- **Failures**: `400 Plans.DeckToneInvalid`; `503 Plans.DeckExportNotAvailable` when the add-on is
  not installed.

### Failure, retry and resume

```mermaid
stateDiagram-v2
    [*] --> Running: POST /planning-runs
    Running --> NeedsClarification: intake says no
    Running --> AwaitingBlueprintReview: checkpoint 1
    AwaitingBlueprintReview --> Running: POST /blueprint-decision
    Running --> PlanReady: plan version 1 saved
    Running --> Failed: BlueprintInvalid, TasksInvalid, ModelUnavailable
    Failed --> Running: POST /retry (CanRetry)
    NeedsClarification --> [*]
    PlanReady --> [*]
```

- **A step fails**: the workflow's `RunFailure` step offers a retry; the run is saved `Failed` with
  `CanRetry`. `POST .../planning-runs/{runId}/retry` →
  [RetryPlanningRunHandler](../../src/App/ReqMapper.Application/Services/Planning/RetryPlanningRunHandler.cs)
  queues a `Retry` job; `RetryFailedRunAsync` resumes from the latest checkpoint at the failed step
  (intake, batcher, architect or decomposer). Otherwise `409 Planning.RunNotFailed` or
  `Planning.RunNotResumable`.
- **The app restarts mid-run**: `PlanningRecoveryService` calls `RecoverInterruptedPlanningRunHandler`
  for each `Running` run. If the run's topology version matches the workflow's, it queues a `Resume`
  job when the run has a checkpoint (`ResumeAfterInterruptionAsync` continues from the latest one),
  otherwise a `Start` job. A run on an older workflow topology fails with
  "start a new run"; a run past `PlanningRuns:MaxResumeAttempts` (3) fails with the resume-limit
  error.
- **An unexpected exception**: the run fails with "Planning stopped because of an unexpected error.
  Start a new run."
- Statuses and their meaning: [Run status](../architecture.md#run-status). Spans and logs for one
  run: [Tracing a planning run](../architecture.md#tracing-a-planning-run).

## Part 2: endpoint catalogue

**51 endpoints** are mapped under [src/App/ReqMapper.Api/Endpoints/](../../src/App/ReqMapper.Api/Endpoints)
(51 `MapGet`/`MapPost`/`MapPut`/`MapDelete` calls in 8 files). They are registered in
[EndpointRouteBuilderExtensions](../../src/App/ReqMapper.Api/EndpointRouteBuilderExtensions.cs), which
also maps `/health` and `/health/live`; [Program.cs](../../src/App/ReqMapper.Api/Program.cs) maps
OpenAPI in Development. Those three are not counted. Route IDs are `guid`-constrained, except `{suggestionId}`, which is a string. Handlers live
in `src/App/ReqMapper.Application/Services/<Feature>/`. Rows that read or write projects, plans,
members or alias groups are owner-scoped; `/api/projects/rules`, `/api/resource-pool/member-rules` and
`/api/integrations/*` return configuration or probe results and are not.

### Projects: `/api/projects` ([ProjectEndpoints](../../src/App/ReqMapper.Api/Endpoints/Projects/ProjectEndpoints.cs))

| Method | Route | Use case handler | Request → Response | Persisted/reads | LLM? | Notes |
|---|---|---|---|---|---|---|
| GET | `/` | ListProjectsHandler | – → `ProjectSummaryResponse[]` | reads projects | No — deterministic | sync |
| GET | `/rules` | GetProjectRulesHandler | – → `ProjectRulesResponse` | config only | No — deterministic | sync, form limits |
| POST | `/` | CreateProjectHandler | `ProjectRequest` → 201 `ProjectDetailResponse` | writes project | No — deterministic | sync |
| GET | `/{projectId}` | GetProjectHandler | – → `ProjectDetailResponse` | reads project + documents | No — deterministic | sync |
| PUT | `/{projectId}` | UpdateProjectHandler | `ProjectRequest` → `ProjectDetailResponse` | writes project | No — deterministic | sync |
| DELETE | `/{projectId}` | DeleteProjectHandler | – → 204 | deletes project | No — deterministic | sync |

### Documents: `/api/projects/{projectId}/documents` ([DocumentEndpoints](../../src/App/ReqMapper.Api/Endpoints/Documents/DocumentEndpoints.cs))

| Method | Route | Use case handler | Request → Response | Persisted/reads | LLM? | Notes |
|---|---|---|---|---|---|---|
| POST | `/?fileName=` | UploadRequirementsDocumentHandler | raw body → 202 `DocumentResponse` | file store + document row | No — deterministic | queued (IngestionWorker) |
| GET | `/{documentId}` | GetRequirementsDocumentHandler | – → `DocumentResponse` | reads document | No — deterministic | sync |
| DELETE | `/{documentId}` | DeleteRequirementsDocumentHandler | – → 204 | deletes document row (chunks by DB cascade), then the stored file | No — deterministic | sync; 409 `Planning.DocumentInActiveRun` while a run is active; stops unfinished processing, closes the progress stream |
| GET | `/{documentId}/events` | WatchDocumentProgressHandler | – → `progress` `DocumentProgressEvent` | reads document, progress hub | No — deterministic | SSE |

### Planning runs: `/api/projects/{projectId}/planning-runs` ([PlanningRunEndpoints](../../src/App/ReqMapper.Api/Endpoints/Planning/PlanningRunEndpoints.cs))

| Method | Route | Use case handler | Request → Response | Persisted/reads | LLM? | Notes |
|---|---|---|---|---|---|---|
| POST | `/` | StartPlanningRunHandler | – → 202 `StartPlanningRunResponse` | writes run | Workflow agents (in worker) | queued (PlanningJobWorker) |
| GET | `/latest` | GetLatestPlanningRunHandler | – → `PlanningRunResponse` | reads run | No — deterministic | sync |
| GET | `/{runId}` | GetPlanningRunHandler | – → `PlanningRunResponse` | reads run | No — deterministic | sync |
| GET | `/{runId}/events` | WatchPlanningRunHandler | – → `progress`, `agent-text`, `external-call` | reads run, progress hub | No (relays agent text) | SSE |
| GET | `/{runId}/evidence` | GetPlanningRunEvidenceHandler | – → `RequirementsDigestResponse` | reads digest | No — deterministic | sync |
| GET | `/{runId}/blueprint` | GetPlanningRunBlueprintHandler | – → `BlueprintResponse` | reads blueprint | No — deterministic | sync, carries chat limits |
| POST | `/{runId}/blueprint/swap-suggestions` | SuggestSwapsHandler | `SwapSuggestionsRequest` → `SwapSuggestionsResponse` | reads run + blueprint, saves nothing | SwapSuggester | sync |
| POST | `/{runId}/blueprint/discussion` | DiscussBlueprintHandler | `BlueprintDiscussionRequest` → `BlueprintDiscussionResponse` | reads run + blueprint, saves nothing | BlueprintAdvisor | sync |
| POST | `/{runId}/blueprint-decision` | DecideBlueprintHandler | `BlueprintDecisionRequest` → 202 `PlanningRunAccepted` | writes run | TaskDecomposer, GapRiskReviewer (in worker) | queued |
| POST | `/{runId}/retry` | RetryPlanningRunHandler | – → 202 `PlanningRunAccepted` | writes run | Failed step's agent (in worker) | queued |

### Plan versions: `/api/projects/{projectId}/plan-versions` ([PlanVersionEndpoints](../../src/App/ReqMapper.Api/Endpoints/Plans/PlanVersionEndpoints.cs))

| Method | Route | Use case handler | Request → Response | Persisted/reads | LLM? | Notes |
|---|---|---|---|---|---|---|
| GET | `/` | ListPlanVersionsHandler | – → `PlanVersionListResponse` | reads versions | No — deterministic | sync |
| GET | `/compare?from&to` | ComparePlanVersionsHandler | – → `PlanVersionComparisonResponse` | reads two versions | No — deterministic | sync |
| GET | `/latest` | GetLatestPlanVersionHandler | filter → `PlanVersionResponse` | reads version, pool, aliases | No — deterministic | sync, risks found on read |
| GET | `/{versionId}` | GetPlanVersionHandler | filter → `PlanVersionResponse` | reads version, pool, aliases | No — deterministic | sync |
| POST | `/{versionId}/estimate-changes` | ChangeTaskEstimateHandler | `EstimateChangeRequest` → 201 `PlanVersionResponse` | writes next version | No — deterministic | sync, re-allocates |
| POST | `/{versionId}/pin-changes` | ChangeTaskPinHandler | `PinChangeRequest` → 201 `PlanVersionResponse` | writes next version | No — deterministic | sync, re-allocates |
| POST | `/{versionId}/suggestions/{suggestionId}/apply` | ApplyAllocationSuggestionHandler | filter → 201 `PlanVersionResponse` | writes next version | No — deterministic | sync |
| POST | `/{versionId}/restore` | RestorePlanVersionHandler | `RestorePlanVersionRequest` → 201 `PlanVersionResponse` | writes next version | No — deterministic | sync |
| POST | `/{versionId}/commentary` | ReviewPlanVersionHandler | – → `PlanCommentaryResponse` | reads version, saves commentary | ResourceMatcher | sync, text also on SSE |
| POST | `/{versionId}/risk-review` | ReviewPlanRisksHandler | – → `PlanRisksResponse` | reads version, saves review | GapRiskReviewer | sync |
| GET | `/{versionId}/deck?tone=` | ExportPlanDeckHandler | – → `.pptx` file | reads version, blueprint | Presentation (falls back to fixed text) | sync download |
| GET | `/{versionId}/commentary/events` | WatchPlanCommentaryTextHandler | – → `agent-text` `AgentTextResponse` | commentary text hub | No (relays agent text) | SSE |

### What-if: `/api/projects/{projectId}/plan-versions/{versionId}/what-if` ([WhatIfEndpoints](../../src/App/ReqMapper.Api/Endpoints/Plans/WhatIfEndpoints.cs))

| Method | Route | Use case handler | Request → Response | Persisted/reads | LLM? | Notes |
|---|---|---|---|---|---|---|
| POST | `/parse` | ParseWhatIfHandler | `WhatIfMessageRequest` → `WhatIfPreviewResponse` | reads version + pool, saves nothing | WhatIfParser | sync |
| POST | `/check` | CheckWhatIfHandler | `WhatIfChangesRequest` → `WhatIfPreviewResponse` | reads version + pool, saves nothing | No — deterministic | sync |
| POST | `/apply` | ApplyWhatIfHandler | `WhatIfChangesRequest` + filter → 201 `PlanVersionResponse` | writes next version | No — deterministic | sync; 400 with rejected changes |

### Resource pool: `/api/resource-pool` ([ResourcePoolEndpoints](../../src/App/ReqMapper.Api/Endpoints/ResourcePool/ResourcePoolEndpoints.cs))

| Method | Route | Use case handler | Request → Response | Persisted/reads | LLM? | Notes |
|---|---|---|---|---|---|---|
| GET | `/members` | ListTeamMembersHandler | – → `TeamMemberResponse[]` | reads members | No — deterministic | sync |
| GET | `/members/{memberId}` | GetTeamMemberHandler | – → `TeamMemberResponse` | reads member | No — deterministic | sync |
| POST | `/members` | AddTeamMemberHandler | `AddTeamMemberRequest` → 201 `TeamMemberResponse` | writes member | No — deterministic | sync |
| PUT | `/members/{memberId}` | UpdateTeamMemberHandler | `UpdateTeamMemberRequest` → `TeamMemberResponse` | writes member | No — deterministic | sync |
| DELETE | `/members/{memberId}` | DeleteTeamMemberHandler | – → 204 | deletes member | No — deterministic | sync |
| GET | `/member-rules` | GetTeamMemberRulesHandler | – → `TeamMemberRulesResponse` | config only | No — deterministic | sync, form limits |

### Skill aliases: `/api/resource-pool` ([SkillAliasEndpoints](../../src/App/ReqMapper.Api/Endpoints/SkillAliases/SkillAliasEndpoints.cs))

| Method | Route | Use case handler | Request → Response | Persisted/reads | LLM? | Notes |
|---|---|---|---|---|---|---|
| GET | `/skills` | GetPoolSkillsHandler | – → `PoolSkillsResponse` | reads members, aliases | No — deterministic | sync |
| GET | `/skill-alias-groups` | ListSkillAliasGroupsHandler | – → `SkillAliasGroupResponse[]` | reads groups | No — deterministic | sync |
| POST | `/skill-alias-groups` | CreateConfirmedSkillAliasGroupHandler | `SkillAliasGroupRequest` → 201 `SkillAliasGroupResponse` | writes confirmed group | No — deterministic | sync |
| PUT | `/skill-alias-groups/{groupId}` | UpdateSkillAliasGroupHandler | `SkillAliasGroupRequest` → `SkillAliasGroupResponse(Id, CanonicalName, Aliases, Status)` | writes group | No — deterministic | sync |
| DELETE | `/skill-alias-groups/{groupId}` | DeleteSkillAliasGroupHandler | – → 204 | deletes group | No — deterministic | sync |
| POST | `/skill-alias-groups/{groupId}/confirm` | ConfirmSkillAliasGroupHandler | – → `SkillAliasGroupResponse(Id, CanonicalName, Aliases, Status)` | writes group | No — deterministic | sync |
| POST | `/skill-alias-groups/{groupId}/reject` | RejectSkillAliasGroupHandler | – → `SkillAliasGroupResponse(Id, CanonicalName, Aliases, Status)` | writes group | No — deterministic | sync |
| POST | `/skill-alias-groups/suggestions` | SuggestSkillAliasesHandler | – → `SkillAliasSuggestionsResponse(CreatedGroups, ConsideredSkillCount, DiscardedGroupCount)` | writes suggested groups | SkillAliasSuggester | sync |

### Integrations: `/api/integrations` ([IntegrationsEndpoints](../../src/App/ReqMapper.Api/Endpoints/Integrations/IntegrationsEndpoints.cs))

| Method | Route | Use case handler | Request → Response | Persisted/reads | LLM? | Notes |
|---|---|---|---|---|---|---|
| GET | `/llm-endpoints` | GetLlmEndpointStatusHandler | – → `LlmEndpointStatusResponse` | startup probe cache | No — deterministic | sync |
| GET | `/external-tools` | GetExternalToolsStatusHandler | – → `ExternalToolsStatusResponse` | configuration | No — deterministic | sync |

Count by group: 6 + 4 + 10 + 12 + 3 + 6 + 8 + 2 = 51.
