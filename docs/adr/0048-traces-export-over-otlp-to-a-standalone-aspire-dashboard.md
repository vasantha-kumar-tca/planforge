# 0048. Traces export over OTLP to a standalone Aspire dashboard

- **Status**: Accepted (2026-12-08); amended in part by [0052](0052-information-logs-export-over-otlp-and-agent-tagged-llm-spans.md) (log export, trace sampler)
- **Date**: 2026-12-08
- **Extends**: [ADR 0003](0003-llm-access-through-ichatclient.md) (OpenTelemetry in the chat
  client pipeline), [ADR 0010](0010-openai-compatible-endpoints-with-per-agent-models.md),
  [ADR 0015](0015-external-mcp-tools-through-a-host-port.md) (one activity per external call)

## Context

NFR-9 asks for an OpenTelemetry activity per ingestion stage and agent step, and NFR-10 for a
traced external call. Day 9 shows them live in a dashboard. Today the agents library has one
`ActivitySource` (`PlanForge.Agents`, one span per agent step and per external tool call), and the
LLM pipeline calls `UseOpenTelemetry`, but no host listens and nothing exports: no span leaves the
process. Ingestion and the workflow stages have no spans.

Forces: the agents library must stay host-independent (golden rule 4). Tracing is optional: a
missing or stopped dashboard must never fail or slow a plan (A4). Spans must never carry document
text, prompts, keys or full model answers (NFR-7, A5). A planning run is two or three background
jobs (start, resume after checkpoint 1, retry), separated by a human pause and possibly a
restart, but the user wants one trace per run (A2).

## Decision

- **Dashboard**: the standalone Aspire dashboard image runs as a compose service without a
  profile, so plain `docker compose up` starts it. Anonymous access, loopback-only ports (UI
  18888, OTLP/gRPC 4317), product telemetry opted out. No Aspire AppHost.
- **Export**: the Api (composition root) registers OpenTelemetry tracing with the OTLP exporter
  only when `Telemetry:OtlpEndpoint` is set. It listens to `PlanForge.*` sources only. Traces only:
  logs and metrics are not exported, because Debug logs may hold external tool arguments.
- **Sources**: `PlanForge.Agents` (library: agent steps, workflow stages, external calls),
  `PlanForge.Llm` (Infrastructure: the M.E.AI `OpenTelemetryChatClient`, renamed from its
  experimental default, `EnableSensitiveData = false` set explicitly), `PlanForge.Jobs`
  (Infrastructure: planning and ingestion job root spans) and `PlanForge.Ingestion` (Application:
  ingestion stages, BCL `ActivitySource` only). The library publishes its source
  name as a public constant; it never references an OpenTelemetry package.
- **One trace per run**: each planning job's root span takes a remote parent context derived
  from the run ID (trace ID = the run's 16 GUID bytes). Start, resume and retry jobs land in the
  same trace with no stored state.
- **Allowed span data**: IDs, names, stage, agent, model, token counts, durations, counts, outcome
  and format. Never text from a document, prompt, answer, tool argument or result.

## Alternatives considered

- **Aspire AppHost**: orchestrates the whole stack from C#, but adds a project and a second way
  to start the app next to compose (ADR 0027); the user ruled it out.
- **Always export, with the standard `OTEL_EXPORTER_OTLP_ENDPOINT` default**: the exporter would
  try `localhost:4317` in every environment, including tests and the Testing host. An explicit
  setting is visible in `appsettings` and easy to reason about.
- **Store the start job's `traceparent` on the run**: one real root span, but needs a column and a
  migration for a diagnostic concern, and is lost for runs created before it. The derived context
  needs nothing stored.
- **One trace per job, linked by a run ID tag**: simplest, but the user asked for one trace.
- **MAF's own workflow telemetry**: emits build, superstep, edge and message spans; useful to
  framework authors, noise for a demo, and its names are not our stages.

## Consequences

- Positive: one command shows live traces; the library stays free of exporter packages; an
  unconfigured host behaves exactly as before.
- Negative: the run trace has a parent span that is never exported (the synthetic run context),
  so the dashboard shows each job span as a top-level span of the trace. Two packages in the Api
  (`OpenTelemetry.Extensions.Hosting`, `OpenTelemetry.Exporter.OpenTelemetryProtocol`) and one
  more image to pull on `docker compose up`.
- Enforcement: architecture test: no `OpenTelemetry*` package outside the Api; an Api test that a
  full fake run's span tags contain no document, prompt or answer text; an Infrastructure test
  that the LLM span carries no message content even with
  `OTEL_INSTRUMENTATION_GENAI_CAPTURE_MESSAGE_CONTENT=true`.
