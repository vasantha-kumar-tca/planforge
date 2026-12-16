# Plan: Telemetry logs and visible LLM calls

## 1. Goal

A demo user opens the Aspire dashboard and sees two things. First, the app's Information logs,
linked to the planning run's trace. Second, one span per LLM call, showing the agent, the
model, the input and output tokens, and the duration. Nothing shown is document text, prompt
text, model output or tool arguments. Backend only; no UI.

**Root cause of the missing LLM spans** (found by reading the code; step 1 confirms it with a
test before anything is fixed):

1. **Spans dropped.** On-demand calls (allocation review, What-If, skill aliases, deck
   narrative, risk review on read) run inside HTTP requests. ASP.NET Core creates the request
   `Activity` but nothing listens to `Microsoft.AspNetCore`, so the activity is unsampled. The
   SDK's default `ParentBased(AlwaysOn)` sampler then drops every `PlanForge.*` child, including
   the `chat` span. Planning-run spans hang under the remote, Recorded `PlanningTraceContext`,
   so they are exported.
2. **Spans anonymous.** The run's chat spans are named `chat` and carry no agent name. Four
   agents (RequirementsAnalyst, SkillAliasSuggester, WhatIfParser, Presentation) share chain
   `Default`. There is no request model, because
   [`FallbackChatClient`](../../src/App/PlanForge.Infrastructure/Ai/Middleware/FallbackChatClient.cs)
   exposes no `ChatClientMetadata` and only knows the chain name.

The existing tests missed both causes. They sample everything with an `ActivityListener`, and
the Api tests replace `IChatClient`.

**Acceptance criteria** (from the backlog; refinements in *italics*):

1. With `Telemetry:OtlpEndpoint` set, Information+ app logs appear in Structured logs,
   correlated with the run trace. Debug and Trace are never exported. With no endpoint, nothing
   changes. *`Microsoft.*` and `System.*` categories export at Warning+; open question Q4.*
2. No exported log record holds document text, prompt text, model answers, tool arguments or
   results. *Exported exceptions keep their type and stack frames, not their message (Q3).*
3. Every LLM call is a span in the run's trace. This covers every catalog agent, the fallback
   clients and Presentation. The span carries `gen_ai.agent.name`, the model, input and output
   tokens and the duration, and no content even with
   `OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT=true`. *On-demand calls are not part of a
   run, so their span is a root span in its own trace (Q1).*
4. OpenTelemetry stays in the Api only and libraries use the BCL `ActivitySource`. The
   architecture tests stay green.
5. Tests cover: export registered only with an endpoint, the level floor, the LLM span tags per
   agent, and the no-content guarantee.
6. Docs: the ADR index, `docs/architecture.md` "Tracing a planning run", and the codebase tour
   line on the dashboard.

## 2. Design

- **PlanForge.Domain**, **Application.Contracts**: no change.
- **PlanForge.Application**: `PlanningLog.RunFailed` (Warning) logs `{FailureCode}` only. A new
  Debug `RunFailedDetail` logs the message, which can quote verifier problem text.
- **PlanForge.Agents**:
  - `AgentStepRunner.LogUnusableAnswer` (Warning) keeps agent and attempt. The `{Problem}`
    moves to a new Debug `LogUnusableAnswerDetail`, because a `JsonException` message quotes the
    model's answer.
  - `ExternalToolGuard.LogRejected` (Warning) logs `{Category}`, the `ExternalCallRefusal`
    value, instead of `problem.Message`, which can hold a model-written host. The message moves
    to Debug.
- **PlanForge.Agents.Presentation**: no change. Its calls go through the keyed client below.
- **PlanForge.Infrastructure**:
  - `LlmServiceCollectionExtensions` registers a keyed `IChatClient` for **every**
    `AgentCatalog.All` name: the agent's own route if configured, otherwise the `Default`
    route. The unkeyed client stays for callers without an agent.
  - `LlmChatClientFactory.Create` takes the agent name.
  - `FallbackChatClient` takes `routeName` and `agentName`. At call start it sets
    `gen_ai.agent.name` on `Activity.Current`, so failed calls are tagged too. When an endpoint
    answers, it sets `gen_ai.request.model` and `DisplayName = "chat {model}"` and keeps the
    `planforge.llm.*` tags (chain = route name).
  - `LlmLog` gets the real agent name.
  - `UseOpenTelemetry(... EnableSensitiveData = false)` stays. The `configure` callback runs
    after the client reads the environment variable, so it wins; tests prove it.
- **PlanForge.Api** (`Telemetry/`):
  - `AddPlanForgeTelemetry` sets `AlwaysOnSampler` on tracing.
  - With an endpoint, it also adds `WithLogging`: the `ExportedLogRecordRedactor` processor,
    then an OTLP exporter (gRPC, same endpoint), with `IncludeFormattedMessage = true` and
    `IncludeScopes = false`.
  - New `ExportedLogLevels` (static, named constants) applies
    `AddFilter<OpenTelemetryLoggerProvider>` rules: default Warning, `PlanForge` Information,
    `Microsoft.Hosting.Lifetime` Information.
  - A `PostConfigure<LoggerFilterOptions>` drops any configured OpenTelemetry-provider rule
    (`Logging:OpenTelemetry:LogLevel:*`) at startup and on every reload, so the floor cannot be
    lowered from config (changed after review; such a key is ignored).
  - New `ExportedLogRecordRedactor : BaseProcessor<LogRecord>`: in `OnEnd` it sets
    `Exception = null` and adds the attributes `exception.type` (full name) and
    `exception.stacktrace` (frames from `new StackTrace(ex)`, no message).
- **src/web**: no change.

**Patterns.** The redactor is a Pipeline processor, the single place that guarantees no
exception message leaves the process. It is easier to read than guarding every log site.
Log level floors live in code rather than `appsettings`, so the guarantee cannot be lost by
editing config. **No new packages**: `OpenTelemetry.Extensions.Hosting` and the OTLP exporter
already include logging.

### Information+ log audit

| Statement | Level | Content risk | Action |
|---|---|---|---|
| `AgentStepRunner.LogUnusableAnswer` `{Problem}` | Warning | JSON error quotes the answer | Problem to Debug |
| `ExternalToolGuard.LogRejected` `{Reason}` | Warning | model-written URL host | Log category; message to Debug |
| `ExternalToolGuard.LogFailed` + exception | Warning | exception message from server | Redactor |
| `PlanningLog.RunFailed` `{FailureMessage}` | Warning | verifier problem text | Code only; message to Debug |
| `ChunkAnalysisVerifier.LogDropped` `{DocumentName}` | Information | uploaded file name | Keep; Q2 |
| `DeckGenerator.LogNarrativeRejected` `{Problem}` | Information | fixed verifier strings + code label | Developer confirms `subject` is a code label |
| `ExternalToolsLog.ServerUnavailable` `{Reason}` | Warning | connection reason | Keep; exception via redactor |
| `LlmLog` 1-6, `ExternalToolGuard.LogSucceeded`, workers, recovery, `DatabaseInitializer`, reviewer drop counts | Info/Warning | IDs, names, codes, counts | Keep |
| Every `LogModelFailed(Exception)` | Warning | exception message | Redactor |
| `LlmLog.EndpointAnswered`, `LogArguments`, `LogQuoteDropped`, `LoggingChatClient` | Debug/Trace | content | Never exported (floor) |

**How the guarantee holds:** the level floor keeps Debug content statements out, the redactor
removes exception messages, and the remaining Information+ statements take only safe
parameters. The tests in §6 check the output (forbidden strings across all exported records)
rather than the code.

## 3. Contracts

No HTTP, DTO or Angular contract changes. Internal signatures:

```csharp
// Infrastructure/Ai/LlmChatClientFactory.cs
public IChatClient Create(string routeName, string agentName, LlmRouteOptions route);

// Infrastructure/Ai/Middleware/FallbackChatClient.cs
public FallbackChatClient(string routeName, string agentName,
    IReadOnlyList<LlmChainEntry> chain, int maxBlankRetriesPerEndpoint, ILogger logger);
public const string AgentNameTag = "gen_ai.agent.name";
public const string RequestModelTag = "gen_ai.request.model";

// Api/Telemetry/ExportedLogRecordRedactor.cs
internal sealed class ExportedLogRecordRedactor : BaseProcessor<LogRecord>
{ public override void OnEnd(LogRecord data); }

// Api/Telemetry/ExportedLogLevels.cs
internal static class ExportedLogLevels
{ public static ILoggingBuilder AddExportedLogLevels(this ILoggingBuilder logging); }
```

The unkeyed `IChatClient` uses `agentName = LlmChatClientFactory.DefaultChainName`.

Chat span tags: `gen_ai.agent.name`, `gen_ai.request.model`, `gen_ai.response.model`,
`gen_ai.usage.input_tokens`, `gen_ai.usage.output_tokens`, `planforge.llm.profile`, `.endpoint`,
`.model`, `.chain`. The duration is the span's own duration.

## 4. Flow

**Main (planning run, endpoint set):**

1. `PlanningJobWorker` starts `planforge.planning.job` under `PlanningTraceContext.For(runId)`.
2. The stage executor starts `planforge.workflow.stage`, and `AgentStepRunner` starts the step
   span.
3. `ChatClientAgent` calls the keyed `IChatClient`.
4. `OpenTelemetryChatClient` starts `chat`, and `FallbackChatClient` tags `gen_ai.agent.name`.
5. The endpoint answers. `FallbackChatClient` sets the model and renames the span
   `chat gpt-…`. The OTel client adds the tokens.
6. Logs written inside the span (for example `LlmLog.EndpointSkipped`) carry the trace and span
   IDs, pass the floor and the redactor, and go out over OTLP.
7. In the dashboard, Structured logs filtered by trace ID shows the run's logs.

**On-demand (What-If):** the HTTP request activity is unsampled. `AlwaysOnSampler` still
records the `chat` span tagged `WhatIfParser`, which appears as a root span.

**Failure:** every endpoint fails. The `chat` span ends with Error status and keeps
`gen_ai.agent.name`. `LlmLog.EndpointFailedTransiently` (Warning) is exported with its
exception reduced to type and stack frames.

## 5. UX

n/a (backend only).

## 6. Tests

**PlanForge.Api.IntegrationTests** (`Telemetry/`):

- `LogExportStartupTests`:
  - no `LoggerProvider` from OpenTelemetry without an endpoint;
  - one registered with an endpoint;
  - `Logging:OpenTelemetry:LogLevel:Default=Debug` is ignored at startup and after a reload;
  - the existing unreachable-endpoint upload test still passes with logs on.
- `ExportedLogTests`, with a collecting `BaseProcessor<LogRecord>` added through
  `ConfigureOpenTelemetryLoggerProvider` after the redactor:
  - `PlanForge.*` Information is exported with the active TraceId;
  - `PlanForge.*` Debug is not;
  - `Microsoft.*` Information is not, Warning is;
  - an exception record has no `Exception`, does have `exception.type`, and its message string
    appears nowhere.
- `LlmSpanExportTests`, through the real SDK pipeline: `LlmTestHost` with a stubbed `Llm`
  handler, a collecting span processor, and no `ActivityListener`:
  - **reproduction (step 1, red first):** a What-If call exports a `chat` span;
  - a full fake run exports chat spans for RequirementsAnalyst, SolutionArchitect,
    TaskDecomposer and GapRiskReviewer, each with agent, model and tokens, all with the run's
    trace ID;
  - allocation review, What-If, alias suggestion and deck narrative each export a chat span
    named for their agent;
  - forbidden strings (the SampleScenario list plus prompt tags) appear in no exported span
    attribute, event or log record, also with
    `OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT=true`. The variable is set in a
    non-parallel collection and restored in `DisposeAsync`.

**PlanForge.Infrastructure.Tests:**

- `LlmChatSpanTests`, extended:
  - non-streaming and streaming spans carry `gen_ai.agent.name`, `gen_ai.request.model`, name
    `chat {model}` and tokens;
  - a call where every endpoint fails still carries the agent tag;
  - with the capture variable set, `EnableSensitiveData` is false and no content tag appears.
- `LlmRegistrationTests`:
  - a keyed client exists for every `AgentCatalog.All` name;
  - an unrouted agent uses chain `Default`.

**PlanForge.Agents.Tests:**

- `LogUnusableAnswer` and `LogRejected` at Warning hold no problem text or host (fake logger
  assertions); the Debug detail does.

**PlanForge.Application.Tests:** `RunFailed` at Warning holds the code only.

**PlanForge.ArchitectureTests:** no new rule. The existing OpenTelemetry rules must stay green
with the new Api types.

## 7. Work breakdown

One brief. Each step ships its tests.

1. [developer · write-backend-tests] Add `LlmSpanExportTests` through the real SDK pipeline.
   Confirm the What-If chat span is missing and the run's chat spans lack an agent. If the run's
   chat spans are missing entirely, the cause differs from §1: stop and report BLOCKED with
   findings.
2. [developer · configure-llm-provider] Add keyed clients for all catalog agents, the
   `LlmChatClientFactory` and `FallbackChatClient` signatures, and the agent and model tags and
   span name, with Infrastructure tests.
3. [developer · write-backend-tests] Fix the log statements in `AgentStepRunner`,
   `ExternalToolGuard` and `PlanningLog`. Confirm the `DeckGenerator` `subject` is a code label.
   Add Agents and Application tests.
4. [developer · add-api-endpoint] (composition only; no endpoint) In Api `Telemetry/`: the
   sampler, `WithLogging`, `ExportedLogLevels`, the config-key check and
   `ExportedLogRecordRedactor`, with `LogExportStartupTests` and `ExportedLogTests`. Make
   step 1 green.
5. [developer · update-codebase-tour] Update `docs/architecture.md` "Tracing a planning run"
   (agent-named chat spans, on-demand root spans, log export) and the codebase tour line on the
   dashboard to point at ADR 0052. Update
   [opentelemetry-and-aspire-dashboard.md](../dependencies/opentelemetry-and-aspire-dashboard.md)
   if it says traces only.

## 8. Risks and open questions

**Risks:**

- `LogRecord.Exception` and `Attributes` setters in OpenTelemetry 1.21. If they are not
  settable in a processor, report BLOCKED; do not use reflection.
- Streaming token counts need `stream_options.include_usage` through LiteLLM. If absent, the
  streaming span has no tokens. Report it; do not estimate.
- `Activity.Current` inside the streaming iterator: tag before the first `yield`, as the
  existing code does.
- `AlwaysOnSampler` exports every `PlanForge.*` span, including ingestion. This is acceptable
  for a local dashboard.
- Exporter self-logging: the OTLP exporter's own errors go to `EventSource`, not `ILogger`, so
  there is no loop.

**Decided at gate 1:**

- **Q1.** No ASP.NET Core instrumentation package. On-demand LLM calls show as root spans.
- **Q2.** `ChunkAnalysisVerifier.LogDropped` logs the document ID, not the uploaded file name.
- **Q3.** Exported logs drop exception messages and keep the type and stack trace. The console
  keeps them.
- **Q4.** `Microsoft.*` and `System.*` export at Warning+; `PlanForge` and
  `Microsoft.Hosting.Lifetime` export at Information.
- The Harbourview sample yields no risk findings, so its run makes no risk-review call; the run
  test uses Ledgerline.
- Metrics stay out of scope.

## 9. ADRs written

- [docs/adr/0052-information-logs-export-over-otlp-and-agent-tagged-llm-spans.md](../adr/0052-information-logs-export-over-otlp-and-agent-tagged-llm-spans.md)
  (Proposed; amends [0048](../adr/0048-traces-export-over-otlp-to-a-standalone-aspire-dashboard.md)
  in part).
