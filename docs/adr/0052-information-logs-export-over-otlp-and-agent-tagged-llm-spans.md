# 0052. Information logs export over OTLP and agent-tagged LLM spans

- **Status**: Accepted (2026-12-09). Gate-1 decisions: no ASP.NET Core instrumentation (on-demand LLM spans are root spans); `ChunkAnalysisVerifier` logs the document ID, not the file name; exported logs drop exception messages and keep type and stack trace; `Microsoft.*` and `System.*` export at Warning+
- **Date**: 2026-12-09
- **Amends**: [0048](0048-traces-export-over-otlp-to-a-standalone-aspire-dashboard.md) in part
  (adds log export and sets the trace sampler). The rest of 0048 still applies: the standalone
  dashboard, OTLP over gRPC, `PlanForge.*` sources, OpenTelemetry only in the Api, and no content
  in span data.

## Context

ADR 0048 exports traces only. Demo users open the Aspire dashboard and see no structured logs,
and no LLM call from an on-demand feature (allocation review, What-If, skill aliases, deck
narrative). Reading the code shows two causes:

1. **Dropped spans.** ASP.NET Core always creates a request `Activity`. The Api does not listen
   to `Microsoft.AspNetCore`, so that activity is not sampled. The OpenTelemetry SDK's default
   sampler is `ParentBased(AlwaysOn)`, which drops every child of an unsampled local parent. So
   every `PlanForge.*` span started inside an HTTP request is dropped, including every
   on-demand `chat` span. Planning runs are not affected because their spans hang under
   `PlanningTraceContext`, a remote parent marked Recorded.
2. **Anonymous spans.** The run's chat spans are named `chat` and carry no agent name. Four
   agents share the `Default` chain tag, and the spans have no request model, because
   `FallbackChatClient` hides the model metadata and only sees the chain name.

The existing tests did not catch this because they use an `ActivityListener` that samples
everything, and the Api tests replace `IChatClient`.

0048 kept logs out "because Debug logs may hold external tool arguments". That reason is about
Debug only. An audit of every Information+ log statement found three that can carry model
output or model-written text at Warning (a JSON error that quotes the answer, a refused URL's
host, a run failure message). Exception messages can also quote server or model text.

## Decision

1. **Logs.** When `Telemetry:OtlpEndpoint` is set, the Api adds the OpenTelemetry logger
   provider with an OTLP exporter (gRPC, same endpoint). Code sets the floor for that provider
   only: `PlanForge*` and `Microsoft.Hosting.Lifetime` at Information, all other categories at
   Warning. Debug and Trace are never exported. The rules are applied in a post-configure
   step that runs again on every configuration reload and drops any `Logging:OpenTelemetry:LogLevel:*`
   rule, so configuration cannot lower the floor, at startup or later. Console logging does not
   change.
2. **No content in exported logs.** Information+ log statements carry only IDs, names, codes,
   counts and fixed strings. The three statements found in the audit move their content to a
   Debug statement. An `ExportedLogRecordRedactor` processor removes the exception from each
   exported record and keeps only `exception.type` and the stack frames, never the message.
3. **Sampler.** Tracing uses `AlwaysOnSampler`. Every `PlanForge.*` span is exported, including
   spans under an unsampled request activity. They show as root spans or under a missing parent.
   0048 already accepts that.
4. **Every LLM call names its agent.** Infrastructure registers a keyed `IChatClient` for every
   agent in `AgentCatalog.All`. An agent without its own route gets the `Default` route under
   its own name. `FallbackChatClient` tags the current chat span with `gen_ai.agent.name` when
   the call starts. When an endpoint answers, it adds `gen_ai.request.model` and renames the span
   to `chat {model}`. `EnableSensitiveData = false` is set after the environment variable is
   read, so `OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT=true` cannot turn content on.

## Alternatives considered

- **Export Debug too, with a content scrubber.** Pattern-based scrubbing of free text cannot
  prove that no prompt or document text gets through. Not chosen.
- **Add `OpenTelemetry.Instrumentation.AspNetCore`** so on-demand calls get a sampled HTTP root
  span. Adds a package and exports request paths for every request. Left as an open question.
  The sampler change alone makes the LLM spans visible.
- **MAF `OpenTelemetryAgent` / `UseOpenTelemetry` on agents.** It only covers MAF agents, so
  WhatIfParser, SkillAliasSuggester and Presentation calls would be missing. It also brings
  its own content-capture switch. Not chosen.
- **Agent name only on the parent step span.** On-demand calls have no step span, and
  correlating by parent is hard to read in the dashboard. Not chosen.

## Consequences

- Positive: the dashboard shows Information logs linked to the run trace, and one `chat {model}`
  span per LLM call with agent, model, tokens and duration.
- Negative: exported logs lose exception messages (the console keeps them). Unsampled request
  parents leave orphan spans. More telemetry volume in demos.
- Later: adding metrics, or exporting any Debug log, needs a new ADR.
- **Enforcement**:
  - `DependencyRuleTests` keeps OpenTelemetry in the Api only.
  - Api integration tests run the real SDK pipeline with a collecting processor. They check
    that log export is registered only when an endpoint is set, the level floor, trace
    correlation, the exception redaction, and that a configured export level, set at startup or by a reload,
    is ignored.
  - A full fake run through the real chat-client pipeline (stubbed `Llm` HTTP handler) checks
    agent, model and token tags on every agent's chat span. It also checks that no exported span
    or log holds document or prompt text, including with the capture variable set to `true`.
