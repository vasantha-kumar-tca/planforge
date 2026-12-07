# Plan: Stream agent text live

## 1. Goal

While the Solution Architect, the Task Decomposer and the Resource Matcher work, the user sees
their text appear as it is written, inside the step that is already shown today. The streamed text
is a draft. It never changes plan data and is never stored. When the step ends, the verified result
replaces it. If the step fails, the existing inline error replaces it. Covers AC1 to AC5.

Two facts shape the design:
- Every agent answers in **structured JSON**, not prose. Streaming raw JSON would show braces and
  ids, and for the matcher it would show suggestions that C# has not checked yet, which AC2 forbids.
  So the library streams only chosen **narrative string fields** of the JSON. For the matcher that is
  the explanation text and never the suggestions. A small deterministic scanner extracts them.
- An update carries **the whole line written so far**, not a token. The client replaces a line by
  its server-given number, counting from 1, and never appends. Repeats, a missed update, or a
  reconnect can therefore never show text twice (AC3), and a late subscriber catches up with its
  next update.

## 2. Design

- **ReqMapper.Agents.Abstractions**
  - `Streaming/AgentTextUpdate` (record): one line of an agent's draft text, so far.
  - `Streaming/IAgentTextSink`: the callback the caller gives to receive updates. It is a test seam
    and has two implementations now: a workflow event in the library, and a hub adapter in the app.
  - `Planning/AgentTextWritten : PlanningUpdate`: the workflow's draft text for a stage.
  - `IAllocationReviewer.ReviewAsync` gets an optional `IAgentTextSink?` parameter.
- **ReqMapper.Agents**
  - `Agents/StreamedTextExtractor`: a pure state machine. It is fed JSON chunks and reports the
    partial value of the watched string properties (it handles escapes and chunks split mid-token).
  - `AgentStep<T>` gets `StreamedFields` and `TextSink` (both optional). When `TextSink` is set,
    `AgentStepRunner` uses `RunStreamingAsync`, feeds the extractor, and sends a line at most once
    per `ReqMapperAgentsOptions.StreamedTextInterval` (default 250 ms, measured with `TimeProvider`).
    It always flushes a line when its string value closes. Each repair attempt raises `Attempt`.
    Without a sink, the runner keeps today's `RunAsync` path, so the other agents are unchanged.
  - `Workflow/AgentTextEvent` (WorkflowEvent). `SolutionArchitectExecutor` and
    `TaskDecomposerExecutor` pass a sink that calls `context.AddEventAsync`, and
    `PlanningEventMapper` maps the event to `AgentTextWritten`.
  - `AllocationReviewer` passes the caller's sink with `StreamedFields` limited to the explanation text.
  - Limits live in `AgentTextLimits` (maximum lines per attempt, maximum characters per line);
    anything beyond them is dropped, never sent.
- **ReqMapper.Application.Contracts**
  - `Models/Planning/PlanningRunEvent`: an abstract record with two cases,
    `PlanningRunSnapshot(PlanningRunResponse)` and `PlanningAgentText(PlanningRunId, AgentTextResponse)`.
  - `IPlanningProgressPublisher` gains `PublishAgentText(...)`. `IPlanningProgressFeed.Subscribe`
    now returns `ProgressSubscription<PlanningRunEvent>`.
  - `Services/Plans/ICommentaryTextPublisher` and `ICommentaryTextFeed`, keyed by `PlanVersionId`.
- **ReqMapper.Application**
  - `RunPlanningJobHandler.ApplyAsync`: `AgentTextWritten` is published and not saved.
  - `WatchPlanningRunHandler` streams `PlanningRunEvent`. The `UpdatedAt` filter and the end on a
    finished snapshot apply to snapshots only.
  - `ReviewPlanVersionHandler` passes a `CommentaryTextSink` adapter (in `Helpers/Plans/`) that
    publishes to `ICommentaryTextPublisher`.
  - New `WatchPlanCommentaryTextHandler`: it returns `VersionNotFound` or the stream of updates.
- **ReqMapper.Infrastructure**: `PlanningProgressHub` carries `PlanningRunEvent`, and its finished
  rule looks at snapshots only. A new `CommentaryTextHub` reuses `ProgressHub<PlanVersionId, ...>`.
  Text updates use DropOldest, which is safe because each one replaces its line.
- **ReqMapper.Api**: the planning SSE endpoint sends `SseItem`s with the event type `progress`
  (unchanged) or `agent-text`. New endpoint for commentary text.
- **src/web**: the event services parse `agent-text`. The stores hold the draft lines per stage
  (planning) and per version (commentary). The step and commentary components show them in a
  collapsed disclosure marked as a draft; opening it reveals a fixed-height area that scrolls
  inside itself, so streaming never pushes the page down. The disclosure is closed by default.

Patterns: Observer (the existing hub), Adapter (`CommentaryTextSink`), and a state machine for the
scanner. No new project and no new package.

## 3. Contracts

```csharp
public sealed record AgentTextUpdate(string AgentName, int Attempt, int Line, string Text);
public interface IAgentTextSink { ValueTask WriteAsync(AgentTextUpdate update, CancellationToken cancellationToken); }
public sealed record AgentTextWritten(PlanningStage Stage, AgentTextUpdate Update) : PlanningUpdate;
Task<AllocationReviewResult> ReviewAsync(AllocationReviewRequest request, IAgentTextSink? textSink, CancellationToken cancellationToken);
```
- DTO `AgentTextResponse(string Stage, string AgentName, int Attempt, int Line, string Text)`.
  `Stage` is empty for commentary.
- `GET /api/projects/{projectId}/planning-runs/{runId}/events`: unchanged, plus the
  `agent-text` event (an `AgentTextResponse`).
- `GET /api/projects/{projectId}/plan-versions/{versionId}/commentary/events`: SSE, 200 with
  `agent-text` events, 404 ProblemDetails `VersionNotFound`. The server never closes this stream.
  The client closes it when its `POST .../commentary` settles; the POST is unchanged.
- Angular: `AgentText { stage; agentName; attempt; line; text }`, and
  `PlanningStreamEvent` gains `{ kind: 'agent-text'; text: AgentText }`.

## 4. Flow

Main path (planning):
1. The decomposer executor runs its step with a sink, and the runner streams the model's answer.
2. The extractor sees `"title": "Set up CI` and the runner sends `(TaskDecomposer, 1, 3, "Set up CI")`.
3. The library emits `AgentTextEvent`, which becomes `AgentTextWritten`. The job handler publishes
   it to the hub, and the endpoint sends `event: agent-text`.
4. The store replaces line 3 of the `DecomposingTasks` stage, and the step shows the draft.
5. A snapshot that leaves the stage, or ends the run, clears the stage's draft; the verified result
   shows instead (AC3).

Failure: the model fails mid-stream. The step reports `ModelUnavailable` and the run becomes
Failed. The `Failed` snapshot clears the draft and the existing inline error shows (AC4). For the
matcher, the POST returns 503, the client closes the text stream, clears the draft, and shows
today's error. A model that is not configured never streams at all.

Matcher (AC2): explanation lines stream; suggestions arrive only in the POST response, after the
C# checker. The verified explanations then replace the draft, and a draft line the verifier
rejected disappears.

## 5. Tests

- **Agents.Tests**:
  - Extractor: chunks split mid-key, mid-escape and mid-unicode; nested arrays; unwatched fields
    ignored; caps applied.
  - Runner (fake streaming `IChatClient`): throttling with `FakeTimeProvider`; a flush on string
    close; a new `Attempt` on repair; the result is unchanged versus today; without a sink the
    runner makes no streaming call.
  - Workflow: `AgentTextWritten` comes before `StageProgressed(done)` for both agents.
  - Reviewer: suggestion text never reaches the sink; the outcome is unchanged when the sink is null.
- **Application.Tests**:
  - Job handler: publishes text and saves nothing.
  - Watch: a text item does not end the stream and is not dropped by the `UpdatedAt` filter.
  - Review: the sink publishes per version; on failure nothing is stored.
- **Infrastructure.Tests**: a hub with mixed items ends only on a finished snapshot.
- **Api.Tests**: SSE event types `progress` and `agent-text`; commentary events give 404 for an
  unknown version.
- **web**:
  - Services parse `agent-text` and ignore malformed data.
  - Store: replace by line, reset on a new attempt, clear on stage change or failure, and no
    duplicate after a reconnect.
  - Component: renders as text only (an HTML payload shows literally); it is a closed disclosure by
    default and the opened text sits in a fixed-height scroll area; the draft region has no
    `aria-live` while the step announcements stay (AC5); the 503 path leaves no draft.

## 6. Work breakdown

UX: **ux-designer is not needed**, because this only adds a text block inside the existing step
and the existing commentary panel. Visual check at UX review.

1. [ai-agent-engineer · add-maf-agent] Abstractions types, extractor, runner streaming path,
   options, `AgentTextEvent` and mapper, the sink for the architect and decomposer, and the
   reviewer parameter. Agents tests with a fake streaming client.
2. [backend-dev · add-use-case] Contracts `PlanningRunEvent`, publisher and feed changes,
   `RunPlanningJobHandler`, `WatchPlanningRunHandler`, `CommentaryTextSink`, and
   `WatchPlanCommentaryTextHandler`. (Depends on 1.)
3. [backend-dev · add-api-endpoint] Hub changes, `CommentaryTextHub`, the SSE event types and the
   commentary events endpoint. (Depends on 2.)
4. [frontend-dev · consume-agent-stream] Models, `planning-events.service`, a commentary events
   service, the store draft state, and the step and commentary draft blocks (text binding only,
   `white-space: pre-wrap`, no live region). In parallel with 2 and 3, against §3.
5. [test-engineer · write-backend-tests] Application, Infrastructure and Api tests from §5.
6. [test-engineer · write-frontend-tests] Web tests from §5.
7. [docs-sync · update-codebase-tour] A tour line for the extractor and the draft text path.

## 7. Risks and open questions

- **Decision for the user**: stream only narrative fields (recommended), or raw JSON? Raw JSON is
  smaller to build, but it is unreadable and it breaks AC2 for the matcher.
- **Decision for the user**: which fields stream per agent. Proposed: the architect's layer,
  technology and rationale text; the decomposer's epic, story and task titles; the matcher's
  explanation text.
- MAF timing: `AddEventAsync` events must reach `WatchStreamAsync` while the executor still runs,
  not only at the end of the superstep. Step 1 proves this with a test first. If it fails, the
  fallback is to pass `IAgentTextSink` as an optional port into the planning facade instead.
- `FallbackChatClient` already holds updates until the first meaningful one, so a switch of
  endpoint before any text is invisible. A failure after text has shown fails the step (see the
  failure flow).
- Two tabs reviewing the same version see each other's draft lines; this is harmless, because the
  final POST response replaces them.
- Hub DropOldest under heavy text can drop an intermediate stage snapshot. The throttle limits
  this, the next snapshot repairs it, and the capacity can rise from 16 if tests show a need.

## 8. ADRs

No new ADR. The proposed amendment to ADR 0039 is in the report. The user must allow the edit,
because accepted ADRs are otherwise only marked as superseded.
