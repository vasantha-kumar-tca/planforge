# Plan: External tools visibility

## 1. Goal

Users can see whether and how ReqMapper uses external tools (MCP servers): a Settings page with
the startup probe's result, a live line per guarded call in the run panel, a stored per-step
usage summary in the blueprint and risk views, and an "External · Microsoft Learn" badge on every
cited link. Satisfies acceptance criteria 1-8 of the backlog item. Decisions:
[ADR 0047](../adr/0047-external-tool-calls-stream-live-and-usage-is-stored-with-results.md).
UX: [docs/ux/external-tools-visibility.md](../ux/external-tools-visibility.md).

Safety rule for every contract below: no tool result text, no full argument, no API key or
header name, no URL query or fragment, no target over 80 characters.

## 2. Design

- **Agents.Abstractions**: the public types in §3 (port and update in `Streaming/`).
- **Agents**:
  - `ExternalToolArgumentCheck.FindProblem` returns `ArgumentProblem(ExternalCallRefusal
    Category, string Message)?` instead of a string. The message still goes to the model.
  - `ExternalCallTarget` (pure, internal): builds the display target. URL → `host + path`
    (no query, fragment, user info, port). Other → first string argument, whitespace collapsed,
    control and format characters removed. Capped at `ExternalToolLimitsOptions.MaxDisplayTargetLength` (library, `ReqMapperAgents:ExternalTools`)
    (default 80) with "…". Returns null for HiddenCharacter, ArgumentTooLong and
    UnsupportedArgument; returns the parsed host only for UrlNotAllowed.
  - `ExternalCallReporter` (internal): wraps the optional sink. On a sink exception it logs once,
    turns the sink off and continues (the `AgentStepRunner` text-sink rule). Never throws,
    except cancellation.
  - `ExternalToolGuard`: after the checks pass, reports `Running`, then `Done`, `Failed` or
    `TimedOut`. A refusal reports `Refused` with the category. The ledger record gains
    `ExternalCallRefusal? Refusal` and `bool TimedOut`.
  - `ExternalToolUsageBuilder` (pure, internal): ledger records plus unavailable sources →
    `ExternalToolUsage?`. Null when the agent got no tools and no source was unavailable.
  - `AgentStep` gains `CallSink`; `AgentStepResult` gains `ExternalToolUsage? Usage`.
  - `SolutionArchitectExecutor` sums usage over its rounds (`ExternalToolUsage.Add`) and passes
    it to `BlueprintVerifier`, which sets it on the `TechBlueprint` it builds.
    `BlueprintDecisionApplier` copies it to the approved blueprint.
  - `WorkflowEventCallSink` emits `PlanningExternalCallEvent(stage, update)`;
    `PlanningEventMapper` maps it to `ExternalToolCalled`.
  - Risk facade: passes `callSink` to its step; sets `RiskReview.ExternalTools`.
- **Application.Contracts**: `Services/Integrations/IExternalToolsStatusReader` and its
  snapshot records; `Models/Planning/PlanningExternalCall` (a new `PlanningRunEvent`);
  `IPlanningProgressPublisher.PublishExternalCall`.
- **Application**:
  - `Helpers/ExternalTools/DisplayNameFormatter`: splits PascalCase ("MicrosoftLearn" →
    "Microsoft Learn"); `GapRiskReviewer` maps to "Gap & Risk Reviewer" through a small map,
    the same label the run panel uses.
  - `Helpers/ExternalTools/ExternalToolKindClassifier`: tool name ending `_search` → Search,
    `_fetch` → Fetch, else Other.
  - `Services/Planning/PlanningRunCallSink` (mirrors `PlanningRunTextSink`).
  - `RunPlanningJobHandler`: new `ExternalToolCalled` case → `presenter.PublishExternalCall`,
    never saved. The risk review gets a `PlanningRunCallSink`.
  - `ReviewPlanRisksHandler` passes `callSink: null`.
  - `Services/Integrations/GetExternalToolsStatusHandler` (sync, like the LLM handler).
  - Blueprint and risk response builders add `externalTools` and `citedPages` (distinct
    reference URLs in choice or narrative order). `ExternalReferenceResponse` gains
    `SourceDisplayName`.
- **Infrastructure**:
  - `Agents/ExternalTools/ExternalToolsProbeResults`: lock-based cache implementing the reader,
    mirroring `LlmEndpointProbeResults`; states Pending, Running, Completed, NotConfigured.
  - `ExternalToolsStartupProbe` writes it: per server, reachable or not, `CheckedAt` from
    `TimeProvider`, failure category (Timeout, Refused, HttpError, Other: no exception text),
    `MissingTools` (allow-listed but not offered). The `Host` comes from `Uri.Host`, never the
    full URL.
  - `PlanningProgressHub.PublishExternalCall`.
- **Api**: `GET /api/integrations/external-tools`; `PlanningRunEndpoints.ToSseItem` maps
  `PlanningExternalCall` to SSE type `external-call`.
- **Domain**: no change. **Persistence**: no migration; usage lives inside the existing jsonb
  (`TechBlueprint` columns and `RiskReviewColumn`). Old rows deserialize with `null`.
- **src/web**: new lazy feature `features/settings/`; sidebar link; `external-call-lines` and
  `external-tools-summary` in `features/projects/components/`; `shared/ui/external-source-badge/`
  used by `source-links`.

Patterns: Null Object (no sink), Decorator (guard), cache-aside reader (as the LLM status), all
existing.

## 3. Contracts

**Library (public, XML docs)**
```csharp
public interface IExternalToolCallSink
{ ValueTask CallReportedAsync(ExternalToolCallUpdate update, CancellationToken cancellationToken); }
public sealed record ExternalToolCallUpdate(string AgentName, string SourceName, string ToolName,
    int CallNumber, ExternalCallStatus Status, ExternalCallRefusal? Refusal, string? Target);
public enum ExternalCallStatus { Running, Done, Refused, Failed, TimedOut }
public enum ExternalCallRefusal { UrlNotAllowed, BudgetUsedUp, ArgumentTooLong, HiddenCharacter, UnsupportedArgument }
public sealed record ExternalToolUsage(string AgentName, IReadOnlyList<ExternalSourceUsage> Sources);
public sealed record ExternalSourceUsage(string SourceName, int Calls, int Refused, int Failed, bool Unavailable);
// TechBlueprint, RiskReview: public ExternalToolUsage? ExternalTools { get; init; }
// PlanningUpdate: sealed record ExternalToolCalled(PlanningStage Stage, ExternalToolCallUpdate Update)
// IRiskReviewer: ReviewAsync(RiskReviewRequest request, IAgentTextSink? textSink,
//     IExternalToolCallSink? callSink, CancellationToken cancellationToken)
```
`Calls` counts every ledger record including refused; `Refused` and `Failed` (failed plus timed
out) are subsets. `CallNumber` is 1-based per agent step.

**Contracts port**
```csharp
public interface IExternalToolsStatusReader { ExternalToolsSnapshot Read(); }
public sealed record ExternalToolsSnapshot(ExternalToolsProbeState State, IReadOnlyList<ExternalToolServerSnapshot> Servers);
public sealed record ExternalToolServerSnapshot(string Name, string Host, ExternalToolServerStatus Status,
    ExternalToolFailureKind? FailureKind, DateTimeOffset? CheckedAt,
    IReadOnlyDictionary<string, IReadOnlyList<string>> AgentTools, IReadOnlyList<string> MissingTools);
```

**Endpoint**: `GET /api/integrations/external-tools` → 200 always (no ProblemDetails cases; an
unconfigured host returns `probe: "NotConfigured"`, `servers: []`).
```
ExternalToolsStatusResponse { probe: Pending|Running|Completed|NotConfigured, servers: ExternalToolServerStatusItem[] }
ExternalToolServerStatusItem { name, displayName, host, isOn: bool, status: Pending|Reachable|Unreachable,
  reason: string|null (fixed copy per failure kind), checkedAt: string|null,
  agents: AgentToolGrantItem[], missingTools: string[] }
AgentToolGrantItem { agentName, agentDisplayName, tools: string[] }
```
`isOn` = at least one agent has granted tools.

**SSE** `event: external-call`, data `ExternalCallResponse { runId, stage (PlanningRunStage),
agentName, agentDisplayName, sourceName, sourceDisplayName, toolName, toolKind: Search|Fetch|Other,
callNumber, status, refusal: string|null, target: string|null }`.

**Changed responses**
- `BlueprintResponse` + `externalTools: ExternalToolUsageResponse | null`, `citedPages: ExternalReferenceResponse[]`.
- `PlanRisksResponse` + the same two fields, from the stored risk review.
- `ExternalToolUsageResponse { agentName, agentDisplayName, sources: ExternalSourceUsageResponse[] }`;
  `ExternalSourceUsageResponse { sourceName, sourceDisplayName, calls, refused, failed, unavailable }`.
- `ExternalReferenceResponse` + `sourceDisplayName`.

**Angular models**: interfaces with the same names and fields in
`features/settings/models/external-tools.model.ts`, `features/projects/models/planning.model.ts`
(`ExternalCall`, `ExternalToolUsage`) and `risk.model.ts`. `ExternalReference` +
`sourceDisplayName`.

## 4. Flow

Main: Solution Architect calls `microsoft_docs_search`.
1. Guard checks the argument and the budget, records nothing yet, reports `Running` (target
   "Azure Service Bus") → `ExternalCallReporter` → `WorkflowEventCallSink` →
   `PlanningExternalCallEvent`.
2. Facade maps it to `ExternalToolCalled` → `RunPlanningJobHandler` →
   `PublishExternalCall` → hub → SSE `external-call` → store adds the line.
3. MCP returns; the guard records `Succeeded` in the ledger and reports `Done`; the line is
   replaced in place.
4. Step ends; `ExternalToolUsageBuilder` builds the usage; the verifier sets it on the
   `TechBlueprint`; the repository stores it in jsonb; `GET blueprint` returns it.

Failure: argument `https://example.com/x` → `FindProblem` returns `UrlNotAllowed`; ledger
records `Rejected` with the refusal; reporter sends `Refused`, target "example.com"; the model
gets the error message and the run continues. If the sink throws, the reporter logs once and
stops reporting; the step result is unchanged.

Unreachable server: `UnavailableSources` contains it, no calls happen, the usage has
`unavailable: true`; the existing warning still shows.

## 5. UX

Full spec: [docs/ux/external-tools-visibility.md](../ux/external-tools-visibility.md) (flow,
screen map, four wireframes, states, keyboard, copy, checklist). Design system: new pattern
*External source badge*; icons `nav-settings`, `ban`, `clock`; nav link "Settings"; no new
tokens.

## 6. Tests

- **Agents**: `ExternalCallTarget` (query, fragment, user info, port dropped; control and bidi
  characters removed; 81 → 80 with "…"; null for hidden categories); one `FindProblem` case
  per category; guard reports per outcome (Refused has no Running); a throwing sink is turned
  off and the call still returns; cancellation propagates; usage counts equal the ledger (AC 6);
  two rounds summed; applier keeps usage; mapper emits `ExternalToolCalled`; checkpoint
  round-trip with and without usage.
- **Application**: job handler publishes, never saves; risk call sink passed, null on demand;
  formatter and classifier; responses map usage, distinct cited pages, null; status handler.
- **Infrastructure**: cache states; probe writes reachable and unreachable with fake
  `TimeProvider` time, missing tools, host only; database round-trip with usage, and an old row
  loads with null (AC 6).
- **Api**: endpoint in Testing → `NotConfigured` (AC 2); SSE `external-call`; AC 8 test: no key
  value, header name, "?" or target over 80 in any response or SSE payload.
- **Web**: settings store, service, cards in four states, nav link; call lines copy and
  in-place replace; store event handling; summary absent on null; badge and accessible name.

## 7. Work breakdown

One developer brief; steps in order; 6 and 7 can start once §3 is fixed.

1. [developer · add-agent-tool] Library port, records, `ExternalCallTarget`, categorized
   `FindProblem`, `ExternalCallReporter`, guard reports, ledger fields, usage builder; unit
   tests.
2. [developer · add-workflow-checkpoint] `AgentStep.CallSink`, `AgentStepResult.Usage`,
   `WorkflowEventCallSink`, `PlanningExternalCallEvent`, `ExternalToolCalled`, Solution
   Architect sum, verifier and applier carry usage, risk facade signature and usage; checkpoint
   and mapper tests.
3. [developer · add-use-case] Contracts port and records, `PlanningExternalCall`,
   `PublishExternalCall`; `PlanningRunCallSink`; job handler case; on-demand null; display-name
   and tool-kind helpers; response mapping of usage and cited pages; status handler; tests.
4. [developer · configure-llm-provider] `ExternalToolsProbeResults`, probe writes it, DI;
   `PlanningProgressHub.PublishExternalCall`; infrastructure and database tests.
5. [developer · add-api-endpoint] `GET /api/integrations/external-tools`, SSE `external-call`,
   criterion 8 guard test.
6. [developer · add-angular-feature] `features/settings/` (route, store, api service, page,
   two cards), sidebar link and icons; specs.
7. [developer · consume-agent-stream] `external-call` event in `planning-events.service` and
   `planning-run.store`; `external-call-lines` in the run panel; specs.
8. [developer · build-ui-component] `external-tools-summary` (blueprint and plan tabs),
   `external-source-badge` in `source-links`, model fields; specs.
9. [developer · update-codebase-tour] Tour entries (guard reporting, settings feature);
   `docs/architecture.md` streaming section gains the call sink.

Doc follow-up for **devex-engineer** (not a developer step): `.claude/rules/external-tools.md`
"the guard itself emits nothing" → "reports each call through `ExternalCallReporter` to the
optional `IExternalToolCallSink`"; the "planned code" note at the top is stale.

## 8. Risks and open questions

- Gate 1: show the search phrase (it comes from the user's document)? Default yes, cleaned.
- Gate 1: display cap 80 characters (new option `MaxDisplayTargetLength`).
- Gate 1: accept ADR 0047, including the breaking `IRiskReviewer` signature.
- Gate 1: no migration; usage inside the existing jsonb.
- `isOn` has no configuration switch behind it; it means "some agent has tools".
- When the risk review does not complete, no review is stored, so no risk summary.
- Call lines missed during a reconnect are not replayed; the stored summary is complete.
- Display names for agents other than the two that use tools are not needed now.

## 9. ADRs written

- [docs/adr/0047-external-tool-calls-stream-live-and-usage-is-stored-with-results.md](../adr/0047-external-tool-calls-stream-live-and-usage-is-stored-with-results.md) (Proposed)
