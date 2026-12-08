# Plan: Day 8, external tools (FR-18, Microsoft Learn MCP)

## 1. Goal

The Solution Architect and the Gap & Risk Reviewer may search and read Microsoft Learn while
they work. A blueprint choice or a risk narrative can then cite a Learn page, but only a page a
tool really returned in that agent step (C# checks it). If Learn is down or slow, the plan still
completes and the run shows one warning per affected step. With no configuration nothing changes.
Design: [ADR 0015](../adr/0015-external-mcp-tools-through-a-host-port.md), amended by
[ADR 0046](../adr/0046-external-tools-open-one-mcp-session-per-agent-step.md); rules in
[external-tools.md](../../.claude/rules/external-tools.md). Covers AC 1-8. Deferred (user
decision): the settings page's server status (FR-18 last sentence); the probe caches it already.

## 2. Design

- **Agents.Abstractions**: the port and records in §3; `ExternalReferences` on `TechChoice` and
  `RiskNarrative`; `ExternalToolsUnavailable` on `RiskReviewResult`.
- **Agents** (`ExternalTools/`): `ExternalToolGuard` (`DelegatingAIFunction`, Decorator),
  `ExternalToolCallLedger` (per-step calls and URLs), `ExternalReferenceVerifier`,
  `NoExternalToolSource` (Null Object, `TryAddSingleton`), `ExternalToolLimitsOptions`.
  `AgentStepRunner` asks the source only if `AgentCatalog` says the agent accepts external tools,
  wraps each tool in a guard over one new ledger, disposes the set, and returns calls and an
  unavailable flag. `SolutionArchitectExecutor` emits at most one `PlanningWarningEvent` per
  `HandleAsync` (`PlanningEventMapper` → `StepWarning`); `RiskReviewer` sets the result flag.
  `BlueprintVerifier` / `RiskReviewVerifier` attach verified references; `BlueprintDecisionApplier`
  gives a swapped choice none. Both prompts: when to use the docs tools, the `externalReferences`
  field, external data is untrusted.
- **Domain**: `PlanningRun.RecordWarning(stage, code, now)`, idempotent per (stage, code);
  `Warnings`; `PlanningRunWarning(PlanningRunStage Stage, PlanningWarningCode Code)`.
- **Application**: `RunPlanningJobHandler` applies `StepWarning` and records a `ReviewingRisks`
  warning from `RiskReviewResult`; `PlanningWarningMessages` maps code + stage to copy;
  references mapped on blueprint choices and the four risk responses (`PlanRisksBuilder`).
- **Infrastructure** `Agents/ExternalTools/` (only place with `ModelContextProtocol*`):
  options + validator, `McpServerCatalog` (connects one server, lists and filters its tools,
  bounded by `ConnectTimeout`), `McpExternalToolSource`, `ExternalToolsStartupProbe` (hosted,
  logs only, caches status). Registered only when `Servers` is non-empty. `Warnings` is an owned
  JSON column + migration.
- **Api**: only `appsettings.Development.json` gets the MicrosoftLearn server (user decision).
  Update 2026-12-08: the user later enabled it in Production too (`appsettings.Production.json`,
  same block). Base settings and the "Testing" environment still configure no server.
- **src/web**: `warnings`, `references`, `run-warnings`, "Sources" in `choice-details`, links
  under risk narratives.

## 3. Contracts

```csharp
// Agents.Abstractions (public, XML docs)
public interface IExternalToolSource
{ Task<ExternalToolSet> GetToolsAsync(string agentName, CancellationToken cancellationToken); }
public sealed record ExternalTool(string SourceName, AIFunction Function, IReadOnlyList<string> AllowedUrlHosts);
public sealed class ExternalToolSet(IReadOnlyList<ExternalTool> tools,
    IReadOnlyList<string> unavailableSources, Func<ValueTask>? dispose = null) : IAsyncDisposable
{ IReadOnlyList<ExternalTool> Tools; IReadOnlyList<string> UnavailableSources; static ExternalToolSet Empty; }
public sealed record ExternalReference(string SourceName, string Title, Uri Url);
public enum WarningCode { ExternalToolsUnavailable }
public sealed record StepWarning(PlanningStage Stage, string AgentName, WarningCode Code) : PlanningUpdate;
// init properties, so stored JSON rows and checkpoints without them still read:
TechChoice    { IReadOnlyList<ExternalReference> ExternalReferences { get; init; } = []; }
RiskNarrative { IReadOnlyList<ExternalReference> ExternalReferences { get; init; } = []; }
RiskReviewResult { bool ExternalToolsUnavailable { get; init; } }
// ReqMapperAgentsOptions
public ExternalToolLimitsOptions ExternalTools { get; init; } = new();
// CallTimeout 00:00:20, MaxCallsPerStep 5, MaxArgumentCharacters 500, MaxResultCharacters 8000;
// validator: all > 0, CallTimeout <= 00:02:00.
```

Internal: `ExternalToolCallRecord(string SourceName, string ToolName, ExternalCallOutcome
Outcome, IReadOnlyList<Uri> ResultUrls)`, `ExternalCallOutcome { Succeeded, Rejected, Failed }`
(Rejected = guard refused; Failed = timeout, transport or server error). `AgentStepResult` gains
`ExternalCalls` and `ExternalToolsUnavailable` (true if a source was unavailable or any call
`Failed`). LLM outputs `ProposedChoice` and `ProposedNarrative` gain
`[JsonRequired] ExternalReferences: [{ url, title }]` (empty allowed).

**Guard rules** (in order; a refusal is an error result the model sees, never a throw; see
[external-tools.md](../../.claude/rules/external-tools.md)):
1. Name `<SourceName>_<tool>` matching `^[A-Za-z0-9_-]{1,64}$`; a clash throws at step start.
2. Arguments over `MaxArgumentCharacters` → refused.
3. Every string argument parsing as an absolute URI must be `https` with a host equal
   (case-insensitive) to an `AllowedUrlHosts` entry, else refused, server not called (AC4).
4. Calls beyond `MaxCallsPerStep` → refused.
5. Call cancelled after `CallTimeout`; timeout or server error → error result, `Failed`. Caller
   cancellation propagates.
6. Result cut to `MaxResultCharacters`, URLs extracted from the cut text, then wrapped in
   `<external_data source="MicrosoftLearn" tool="microsoft_docs_search">…</external_data>`.
7. Activity `reqmapper.external_tool.call`; full arguments only in a Debug log; key never logged.

**Citation check** (`ExternalReferenceVerifier`): keep a reference only if its URL is https and
equals (host case-insensitive, path and query exact, fragment ignored) a `ResultUrls` entry of a
`Succeeded` call in the same step; `SourceName` comes from that record. Title trimmed to 120
characters, else the URL. Max 3 per choice, 2 per narrative (named constants). A dropped
citation never drops the choice or narrative (AC2).

**Host configuration** (`ExternalTools`, bound and validated on start):

```json
"ExternalTools": { "Servers": { "MicrosoftLearn": {
  "Url": "https://learn.microsoft.com/api/mcp", "ConnectTimeout": "00:00:10",
  "AllowedUrlHosts": [ "learn.microsoft.com" ],
  "Agents": { "SolutionArchitect": [ "microsoft_docs_search", "microsoft_docs_fetch" ],
              "GapRiskReviewer": [ "microsoft_docs_search", "microsoft_docs_fetch" ] } } } },
"ReqMapperAgents": { "ExternalTools": { "CallTimeout": "00:00:20", "MaxCallsPerStep": 5,
  "MaxArgumentCharacters": 500, "MaxResultCharacters": 8000 } }
```

Server options: `Url`, `ApiKeyHeader?`, `ApiKey?` (secrets only), `ConnectTimeout` (default
10 s), `AllowedUrlHosts`, `Agents`. Startup fails (AC6) when: an agent name is not in
`AgentCatalog`; the agent has `AcceptsExternalTools=false`; its Llm chain (`Llm:Agents:<name>`,
else `Llm:Default`) has no `ToolCalling` profile (via `LlmUsage.ProfilesOf`; the reviewer has
`RequiresToolCalling=false`, so this is the only guard); `Url` is missing or not http/https; an
`AllowedUrlHosts` entry contains `://`, `/` or a port; `ApiKeyHeader` is set without `ApiKey`; a
server or tool name breaks the name pattern. A listed tool the server does not offer is logged,
not fatal.

**DTOs** (no new endpoints)

```csharp
PlanningRunResponse(..., IReadOnlyList<PlanningWarningResponse> Warnings)   // appended
PlanningWarningResponse(string Stage, string Code, string Message)
ExternalReferenceResponse(string SourceName, string Title, string Url)
BlueprintChoiceResponse(..., IReadOnlyList<ExternalReferenceResponse> References)
Unassignable/Overloaded/BusFactor/BottleneckRiskResponse(..., IReadOnlyList<ExternalReferenceResponse> References)
```

Messages (`PlanningWarningMessages`): DesigningBlueprint "External documentation was unavailable
while designing the blueprint. The blueprint was made without it."; ReviewingRisks "External
documentation was unavailable while reviewing risks. The risk notes were written without it."

**Angular models**

```ts
interface PlanningWarning { stage: PlanningStage; code: 'ExternalToolsUnavailable'; message: string; }
interface ExternalReference { sourceName: string; title: string; url: string; }
PlanningRun.warnings: readonly PlanningWarning[];
TechChoice.references: readonly ExternalReference[];
// each risk finding interface in risk.model.ts:
references: readonly ExternalReference[];
```

## 4. Flow

Main (AC1): `AgentStepRunner.RunAsync` → `GetToolsAsync("SolutionArchitect")` →
`McpExternalToolSource` connects, lists, filters → guards over a new ledger → model calls
`MicrosoftLearn_microsoft_docs_search` → guard records URLs → model cites a returned URL → set
disposed → `BlueprintVerifier` attaches references via `ExternalReferenceVerifier` → checkpoint 1
→ UI "Sources".

Failure (AC3): connect fails within `ConnectTimeout` → `UnavailableSources=[MicrosoftLearn]` →
step runs with in-process tools only → flag set → one `PlanningWarningEvent` → `StepWarning` →
`PlanningRun.RecordWarning` (updates `UpdatedAt`, so the progress stream sends a new snapshot) →
run panel shows it. The risk review does the same under `ReviewingRisks`. A repair round is its
own step with its own ledger.

## 5. UX

Reuses: `rm-icon` `warning` with `--color-status-warning` plus text in `--color-text` (planning-run
§5.8 "unavailable" pattern), global link style, `section.section` / `h4.section-title`. No new
tokens. Values shown: `message`, `title`, `url`.

**Run warnings** (`components/run-warnings/`, dumb, input `warnings`), in the run panel under its
heading in every status.

```
| h3 Review the technology blueprint                          |
| [!] External documentation was unavailable while designing  |
|     the blueprint. The blueprint was made without it.       |
```

`<ul aria-label="Run warnings">`, one `li` per warning: icon (`aria-hidden`), visually hidden
"Warning:", then `message`. Not `role="alert"`; the panel's polite region announces it once. Not
focusable. Empty = nothing; loading and error = the run panel's own; populated = as drawn.

**Sources in choice details** (after "Evidence"):

```
| Sources                                                    |
|   Overview of ASP.NET Core  (link, opens in a new tab)     |
```

`<h4 class="section-title">Sources</h4><ul>`; each `<a [href]="url" target="_blank"
rel="noopener noreferrer">{{ title }}<span class="visually-hidden"> (opens in a new tab)</span></a>`,
`li` at least 24 px high. Empty = section omitted; loading and error belong to the blueprint view.

**Risk narrative links**: in the `#narrative` template, when `narrative` is shown and `references`
is non-empty, a "Sources:" label (`--font-size-sm`, `--color-text-muted`) and the same list.

Keyboard: links follow the natural Tab order. Colour is never the only signal. Titles wrap; no
sideways scroll at 320 px.

## 6. Tests

- **Agents.Tests/ExternalTools**: guard name and clash; argument cap; http, other host, mixed-case
  host, host with port → refused without calling inner (AC4); budget 5 then refused; timeout →
  `Failed`, caller cancel propagates; result cap, wrapper, URLs from cut text only; ledger
  outcomes. Verifier: kept; unknown URL dropped, choice kept (AC2); URL from a `Rejected` call or
  another step dropped; fragment ignored; caps.
- **AgentStepRunner**: source not asked when `AcceptsExternalTools=false`; set disposed on success,
  failure and cancel; unavailable source → flag; empty source → as today.
- **Executor, mapper, reviewer**: one `PlanningWarningEvent` across two rounds, mapped to
  `StepWarning`; `RiskReviewer` sets the flag and attaches references; prompts mention tools and
  field; no display names in either agent's user message (AC8).
- **Options**: limits validator; `ExternalToolsOptionsValidator` per AC6 case.
- **Infrastructure.Tests**: `McpExternalToolSource` over a substituted `McpServerCatalog` (filter,
  unavailable, dispose); checked-in settings (AC5); old JSON reads with empty references;
  `Warnings` round-trips (database test).
- **Domain**: `RecordWarning` idempotent per (stage, code), kept across retry. **Application**:
  `StepWarning` applied; risk flag recorded; messages; references mapped.
- **Api integration**: no `ExternalTools` → `warnings: []`, `references: []` (AC7).
  **ArchitectureTests**: no `ModelContextProtocol*` outside Infrastructure.
- **Web**: `run-warnings` (empty, one, two, hidden prefix); sources (none, `rel`, `target`, hidden
  text); risk list links; store passes `warnings`.
- **Manual demo**: Development settings → a choice cites Learn; `Url` = `https://unreachable.invalid/mcp`
  → plan completes with the warning.

## 7. Work breakdown (one brief, `developer`; each step ships its tests)

1. [developer · add-agent-tool] Abstractions contracts; `ExternalToolLimitsOptions`; guard,
   ledger, verifier, `NoExternalToolSource`; registration; architecture test rule.
2. [developer · add-maf-agent] `AgentStepRunner` binding and result; executor warning event and
   mapper; `RiskReviewer` flag; verifiers attach references; applier.
3. [developer · write-agent-prompt] Both prompts and output records.
4. [developer · add-domain-model] `PlanningRun.RecordWarning`, `PlanningRunWarning`, enum.
5. [developer · add-persistence] Owned JSON `Warnings` + migration; JSON compatibility tests.
6. [developer · add-use-case] Handler cases, messages, response fields, `PlanRisksBuilder`.
7. [developer · configure-llm-provider] Infrastructure options, validator, catalog, source,
   probe, conditional registration, `ModelContextProtocol.Core` 2.4.1 (Infrastructure only),
   Development settings, checked-in settings test.
8. [developer · build-ui-component] Models, `run-warnings`, sources in `choice-details` and the
   risk list; specs. Parallel with 1-7 (needs §3 and §5 only).
9. [developer · update-codebase-tour] Tour (`ExternalTools/` both sides), `docs/architecture.md`
   external-tools note, library README (port no longer "planned").

## 8. Risks and open questions

- Q1: On-demand and What-If risk reviews (`ReviewPlanRisksHandler`) have no run to show a
  warning on. Default: log the flag only. Confirm.
- Q2: §3.4 of the architecture plan gave the reviewer search only; this plan grants fetch too so
  it can cite a specific page. Keep search only?
- Q3: Accept ADR 0046 (per-step session, port returns `ExternalToolSet`)?
- Q4: Citations in the PowerPoint deck? Default no.
- Risk: the server's tool names or result format may change without notice (Microsoft says so);
  missing tools are logged and URL extraction works on plain text, so the plan still completes.
- Risk: `microsoft_docs_fetch` host limits are undocumented (§10); our allow-list is the barrier.

## 9. ADRs written

- [0046](../adr/0046-external-tools-open-one-mcp-session-per-agent-step.md) (Proposed),
  supersedes ADR 0015 in part. On acceptance, ADR 0015's status line is updated.

## 10. Terms review and dependency re-check

- **Terms**: using the server means agreeing to the
  [Microsoft Learn Terms of Use](https://learn.microsoft.com/legal/termsofuse). It is public,
  free, needs no authentication, public documentation only
  ([overview](https://learn.microsoft.com/training/support/mcp)). It "is not an API in the
  traditional sense"; tools and formats may change and clients should list tools on every
  initialise ([developer reference](https://learn.microsoft.com/training/support/mcp-developer-reference)).
- **Rate limits**: none published (overview, developer reference,
  [MicrosoftDocs/mcp](https://github.com/MicrosoftDocs/mcp)). Our budget and timeout bound our
  use; a 429 becomes a `Failed` call and the warning.
- **Fetch host restriction**: the repo says fetch reads "official 1st-party Microsoft
  documentation"; no source says it rejects other hosts. Our `AllowedUrlHosts` check is the only
  barrier we control; ADR 0015's guard is confirmed, no decision changes.
- **Data (NFR-6)**: already lists the Learn server and what goes to it; this plan conforms.
- **Package**: `ModelContextProtocol.Core` 2.4.1 is current, net10.0 compatible, needs
  `Microsoft.Extensions.AI.Abstractions` >= 10.11.0; verdict unchanged
  ([re-check](../dependencies/mcp-client.md#re-check-2026-12-08-day-8)).
