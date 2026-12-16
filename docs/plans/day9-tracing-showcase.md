# Plan: Day 9, agent tracing in the Aspire dashboard and three showcase scenarios

## 1. Goal

A presenter runs `docker compose up`, opens the Aspire dashboard and watches one trace per
planning run: workflow stages, agent steps, LLM calls and external tool calls, plus a trace per
upload with its ingestion stages and page counts. Without a dashboard the app behaves as today.
Three synthetic scenarios (Harbourview happy path, a ~150-page public-sector portal with a
mandated stack, a fintech spec with a skill gap) run against the one seeded team. Covers A1-A5,
B1-B5. Design: [ADR 0048](../adr/0048-traces-export-over-otlp-to-a-standalone-aspire-dashboard.md),
[ADR 0049](../adr/0049-sample-pdfs-are-generated-from-checked-in-sources.md), packages:
[evaluation](../dependencies/opentelemetry-and-aspire-dashboard.md). Out of scope (user): demo
video, Aspire AppHost, team import. **No UI change**: no DTO, endpoint or screen changes.

**What exists**: `AgentTelemetry` (`PlanForge.Agents`): one span per agent step
(`AgentStepRunner`) and per external call (`ExternalToolGuard`, tags source, tool, outcome).
`LlmChatClientFactory` calls `UseOpenTelemetry` (default experimental source). **Missing**: any
listener or exporter, workflow stage spans, ingestion spans, job root spans, a run-wide trace.

## 2. Design

- **PlanForge.Agents**: public `PlanForgeAgentsTelemetry.ActivitySourceName = "PlanForge.Agents"`
  (XML docs; `AgentTelemetry.Source` uses it). `AgentTelemetry.StartStage(PlanningStage, string?
  agentName)` starts `planforge.workflow.stage`; each executor's handler wraps its work in it
  (`PlanningStart`, `ChunkBatcher`, `AnalystWorker`, `EvidenceCollector`,
  `EvidenceReducerExecutor`, `SolutionArchitectExecutor`, `BlueprintDecisionExecutor`,
  `TaskDecomposerExecutor`, `CapacityAllocatorExecutor`, `RunFailure`). Step and external call
  spans gain the tags in §3. No OpenTelemetry package in the library.
- **PlanForge.Application**: `IngestionTelemetry` (`Helpers/Documents/`, source
  `PlanForge.Ingestion`, BCL `ActivitySource` only). `ProcessRequirementsDocumentHandler` opens a
  span per stage (`planforge.ingestion.checking|extracting|chunking`) with the tags in §3 and adds
  a `progress` event each time it publishes a new percent (`percent`, `page`).
- **PlanForge.Infrastructure**: `LlmChatClientFactory` passes `sourceName: "PlanForge.Llm"` and
  `configure: client => client.EnableSensitiveData = false` to `UseOpenTelemetry`, and tags the
  chain name. `Telemetry/AppTelemetry` holds the `PlanForge.Jobs` source (Infrastructure never
  references Application, so the job roots have their own). `PlanningJobWorker` starts
  `planforge.planning.job` under `PlanningTraceContext.For(runId)`; `IngestionWorker` starts
  `planforge.ingestion.document`, a new trace per upload. `PlanningTraceContext` (static, pure):
  trace ID = run GUID bytes (big-endian), span ID = bytes 8-15, `isRemote: true`, `Recorded`.
  Seed team: no change expected (§4 check).
- **PlanForge.Api**: `Telemetry/TelemetryOptions` (`OtlpEndpoint`, `Uri?`) + validator;
  `Telemetry/TelemetryRegistration.AddPlanForgeTelemetry(configuration)`: when the endpoint is
  set, `AddOpenTelemetry().ConfigureResource(service.name = "planforge-api")
  .WithTracing(t => t.AddSource("PlanForge.*").AddOtlpExporter(endpoint))`; otherwise registers
  nothing. Called from `Program.cs`. Traces only.
- **compose.yaml**: service `aspire-dashboard` (no profile), pinned image, ports
  `127.0.0.1:18888:18888` and `127.0.0.1:4317:18889`, `ASPIRE_DASHBOARD_UNSECURED_ALLOW_ANONYMOUS`
  and `ASPIRE_DASHBOARD_TELEMETRY_OPTOUT` true. `api` gets
  `Telemetry__OtlpEndpoint: http://aspire-dashboard:18889` and no `depends_on` on it (A4).
- **Samples** (ADR 0049): `samples/requirements/sources/*.md` (+ one CSV), renderer in
  `tests/PlanForge.Testing.Documents/Samples/`, file-based app
  `samples/requirements/generate-samples.cs`, committed PDFs.
- **src/web**: none.

## 3. Contracts

```csharp
// PlanForge.Agents (public)
public static class PlanForgeAgentsTelemetry { public const string ActivitySourceName = "PlanForge.Agents"; }
// PlanForge.Application (internal; the Api listens by the "PlanForge.*" wildcard)
internal static class IngestionTelemetry { public const string SourceName = "PlanForge.Ingestion"; }
// PlanForge.Infrastructure (internal)
internal static class PlanningTraceContext { public static ActivityContext For(PlanningRunId runId); }
internal static class AppTelemetry { public const string JobsSourceName = "PlanForge.Jobs"; public const string LlmSourceName = "PlanForge.Llm"; }
// PlanForge.Api
public sealed class TelemetryOptions { public Uri? OtlpEndpoint { get; init; } }  // section "Telemetry"
// validator: null allowed; else absolute http or https, no user info, no query.
```

**Configuration**: `appsettings.json` `"Telemetry": { "OtlpEndpoint": null }`;
`appsettings.Development.json` `"http://127.0.0.1:4317"`; compose `api`
`Telemetry__OtlpEndpoint`. Testing environment: none.

**Spans** (only these tags; values are IDs, names, enums, numbers):

| Span | Source | Tags |
|---|---|---|
| `planforge.ingestion.document` | Jobs | `planforge.document.id`, `planforge.document.status` (final) |
| `planforge.ingestion.checking` | Ingestion | `planforge.document.format` |
| `planforge.ingestion.extracting` | Ingestion | `planforge.document.pages_read`, `planforge.document.slides_read`, `planforge.document.chunk_count`; events `progress` (`percent`, `page`) |
| `planforge.ingestion.chunking` | Ingestion | `planforge.document.chunk_count` |
| `planforge.planning.job` | Jobs | `planforge.run.id`, `planforge.job.kind`, `planforge.job.outcome` (at end: Handled, NotRun, Stopped, Failed) |
| `planforge.workflow.stage` | Agents | `planforge.stage`, `gen_ai.agent.name` (if any), `planforge.executor` |
| `<AgentName>` (agent step) | Agents | `gen_ai.agent.name`, `planforge.attempts`, `planforge.step.outcome` |
| `chat` | Llm | M.E.AI GenAI conventions: `gen_ai.response.model` (the fallback client picks the model, so no request model), `gen_ai.usage.input_tokens`, `gen_ai.usage.output_tokens`, plus `planforge.llm.chain` |
| `execute_tool <name>` | Llm | from `FunctionInvokingChatClient`; no arguments (sensitive data off) |
| `planforge.external_tool.call` | Agents | `external_tool.source`, `external_tool.name`, `external_tool.outcome`, `external_tool.argument_length` |

The agent name sits on the LLM span's parent (the agent step), which the dashboard shows in the
same trace row path (Q2). Error statuses carry a fixed description (`Unusable answer`), never
model text or a provider's exception message.

## 4. Flow

Main (A2): `POST planning-runs` → job queued → `PlanningJobWorker` starts
`planforge.planning.job` under `PlanningTraceContext.For(runId)` → workflow → stage spans →
agent step spans → `chat` spans (+ `execute_tool`, `planforge.external_tool.call`) → checkpoint
1, job span ends. Approval → resume job → new job span, **same trace ID** → decomposer, allocator,
risk review → plan. Dashboard: one trace, two job spans at the top.

Failure (A4): `OtlpEndpoint` unset → no `TracerProvider`, activities are `null` (`?.` already).
Dashboard down → the batch exporter drops spans on its own thread and logs only to its
`EventSource`; no request or job waits on it.

Scenario check (B4, pool unchanged): seeded team has no `Go`; `Kafka` only Daniel Okafor
(bus factor); portal mandates (`.NET`/`C#`, `Angular`, `PostgreSQL`, `Azure`) have two or more
holders each. A test pins these facts; if one fails, the developer adds one member in
`SampleTeam` (`add-persistence`) and says so.

**Scenarios** (all synthetic, sources in `samples/requirements/sources/`):

1. `harbourview-library-requirements` (3 pages): regenerated from a new source with the same
   text; implicit Azure mandate stays on page 2.
2. `northmere-citizen-portal-requirements` (~150 pages): 40 authored pages (vision,
   mandated platform on page 6: "The portal must be built with .NET and Angular, store data
   in PostgreSQL and run on the council's Azure tenant", accessibility, NFRs) plus a CSV service
   catalogue (~220 services, each with eligibility, integrations, data) as appendices.
3. `ledgerline-payments-requirements` (~25 pages): payment ledger "written in Go" (nobody has
   Go → unassignable + hire/upskill), Kafka event streaming (one holder → bus factor), Angular
   back-office.

## 5. UX

No screen, DTO or copy change (A4: tracing never reaches the user). Existing ingestion progress
shows percent, computed from pages for PDFs: the "page progress" of B2 (Q3). The samples README
tells the presenter where to look in the dashboard (Traces, filter by `planforge.run.id`).

## 6. Tests

- **Agents.Tests** (ActivityListener on `PlanForge.Agents`, scripted fake LLM): a full workflow
  run emits one `planforge.workflow.stage` per executor with the right `planforge.stage`, all under
  the test's parent span (proves `Activity.Current` flows through MAF); step span outcome
  Valid/Repaired/Unusable and attempts; external call span has argument length and outcome for
  Succeeded/Rejected/Failed; no listener → nothing thrown.
- **Application.Tests**: handler stage spans in order, `pages_read` 3 for a 3-page PDF fixture,
  `progress` events, failed document ends the open span with Error and the error code only.
- **Infrastructure.Tests**: `PlanningTraceContext` same input → same IDs, two runs differ, valid
  non-zero IDs; LLM span from `LlmChatClientFactory` over a fake endpoint client has model,
  tokens, chain, and **no message text** with
  `OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT=true` (A5); job worker span parents to the
  run context for start and resume. Seed-team scenario facts (§4). **Drift test** per sample:
  render source in memory = committed PDF (page count, text per page); mandate sentence on its
  README page (B3 page); portal page count ≥ 140.
- **Api.IntegrationTests**: `TelemetryOptions` validator cases; no `Telemetry` section → no
  `TracerProvider` service (A4); endpoint `http://127.0.0.1:1` (nothing listening) → upload and a
  fake run complete (A4). **Scenario tests** (one class, pattern of `PlanningDemoTests`, fake LLM
  per scenario): each PDF uploads, reaches Ready and a run completes to plan version 1 (B1); portal:
  chunk count < `MaxChunksPerDocument`, progress percent increases over at least 10 snapshots
  (B2), the analyst quotes the mandate sentence and the evidence has its page, stance Mandated
  (B3, real quote verifier); fintech: a Go task is unassigned with an upskill/hire
  recommendation and a bus-factor finding for Kafka (B4, real allocator and `PlanRiskAnalyzer`).
  **A5 guard**: an ActivityListener on `PlanForge.*` during the Harbourview run; no tag or event
  value contains any document sentence, prompt marker (`<requirements_digest>`), or the fake key.
- **ArchitectureTests**: `OpenTelemetry*` packages only in the Api; no `OpenTelemetry` type in
  `src/Agents/**`.
- **Docker smoke** (`tests/Docker/`): after `up`, `http://127.0.0.1:18888` returns 200 (A1).
- **Manual (live LLM only)**: A2 visual check in the dashboard (one trace, both job spans, tokens
  shown); B1-B4 judgement with a real model (does it find the portal mandate, propose Go tasks);
  B2 wall time against `Llm:Resilience:AttemptTimeout`. Record results in the sprint review.

Automatable without a live LLM: A1 (smoke), A3, A4, A5, B1-B4 pipeline behaviour. Manual only:
A2 as seen in the dashboard, and whether a real model makes the scenario choices.

## 7. Work breakdown (one brief, `developer`; each step ships its tests)

1. [developer · add-maf-agent] Library telemetry: public source constant, `StartStage` in every
   executor, step span tags, external call argument length; Agents tests; library README "Tracing"
   section (source name, tags, no content).
2. [developer · add-use-case] `IngestionTelemetry` and stage spans in
   `ProcessRequirementsDocumentHandler`; Application tests.
3. [developer · configure-llm-provider] `LlmChatClientFactory` source name, sensitive data off,
   chain tag; `AppTelemetry`, `PlanningTraceContext`, job root spans in both workers;
   Infrastructure tests.
4. [developer · add-api-endpoint] `TelemetryOptions` + validator, `AddPlanForgeTelemetry`,
   packages pinned in `Directory.Packages.props` (Api only), settings files, Api tests,
   architecture test rule.
5. [developer · add-persistence] (infra part) `compose.yaml` dashboard service and `api` variable,
   digest check per the dependency conditions, Docker smoke check.
6. [developer · create-test-data-builders] Samples part: renderer + its tests, sources (three),
   `generate-samples.cs`, regenerated/new PDFs, drift test, seed-team facts test; scenario
   integration tests with per-scenario fake LLMs (B1-B4).
7. [developer · update-codebase-tour] `samples/requirements/README.md` (B5: per scenario, what it
   shows, the cited page, what to look for in the plan and the dashboard, how to regenerate);
   `docs/codebase-tour.md` (tracing setup, `PlanningTraceContext`, samples generator);
   `docs/architecture.md` short "Observability" section with the span tree; root `README.md`
   (dashboard URL, `docker compose up`); `src/Agents/PlanForge.Agents/README.md`.

## 8. Risks and open questions

- Q1: The dashboard starts with plain `docker compose up`, so the database-tests command also
  pulls and runs it (~200 MB once). Acceptable, or a `tracing` profile (then A1 reads
  `docker compose --profile tracing up`)? Default: no profile, as A1 says.
- Q2: A2's "agent name on the LLM call": the agent name is on the parent agent step span, not on
  each `chat` span (agents sharing the Default chain use one client). Accept? Default yes.
- Q3: B2 "page progress": today's percent (from pages) is enough, or show "page 45 of 150" in
  the UI (a DTO field and a UI change)? Default percent only.
- Q4: Accept ADR 0048 and 0049?
- Risk: the dashboard's handling of a trace whose top parent is never exported (ADR 0048
  consequence) is checked in the manual run; fallback is span links plus the run ID tag.
- Risk: MAF may not flow `Activity.Current` into executors; the step-1 test detects it, and the
  fix is to start stage spans with the job context passed in the run state.
- Risk: PdfPig's builder may not be byte-deterministic; the drift test compares text and page
  count, not bytes.

## 9. ADRs written

- [0048](../adr/0048-traces-export-over-otlp-to-a-standalone-aspire-dashboard.md) (Accepted)
- [0049](../adr/0049-sample-pdfs-are-generated-from-checked-in-sources.md) (Accepted)
