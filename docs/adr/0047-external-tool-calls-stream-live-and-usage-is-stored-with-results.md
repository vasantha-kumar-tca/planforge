# 0047. External tool calls stream live, and their usage is stored with the blueprint and risk review

- **Status**: Accepted (gate 1, 2026-12-08)
- **Date**: 2026-12-08
- **Extends**: [ADR 0046](0046-external-tools-open-one-mcp-session-per-agent-step.md) (one MCP
  session per step, unavailable sources) and [ADR 0015](0015-external-mcp-tools-through-a-host-port.md)
  in its remaining parts (guard, ledger, allow-list).

## Context

Since ADR 0046 the Solution Architect and the Gap & Risk Reviewer may call Microsoft Learn
through MCP. Users cannot see any of it: `ExternalToolGuard` "emits nothing"; the step's
`ExternalToolCallLedger` is internal and is read once after the step, only to emit one
"external tools unavailable" warning and to check citations. The backlog item *External tools
visibility* asks for three things the current design cannot give:

1. a stream line per guarded call while the step runs (agent, source, tool, a short capped
   target, outcome with a refusal reason);
2. a per-step summary (calls made, refused, failed, source unavailable) that survives resume
   and an API restart;
3. a Settings card with the startup probe's result.

Forces: the library must stay host-independent (no App, EF Core, ASP.NET Core, MCP types);
display data must never contain tool results, full arguments, API key header names or values,
or URL query strings; a display failure must never fail a step (the `IAgentTextSink` rule);
counts must be deterministic C#, not LLM output; plans created before this change must still
load.

## Decision

1. **New public display port** `IExternalToolCallSink` in `Agents.Abstractions/Streaming`,
   shaped like `IAgentTextSink`: one method, `CallReportedAsync(ExternalToolCallUpdate, ct)`,
   display only, never stored. The update carries agent, source, tool, call number, status
   (`Running`, `Done`, `Refused`, `Failed`, `TimedOut`), a refusal category and a target that
   the library builds deterministically (`ExternalCallTarget`: host and path for URLs, else the
   first string argument, cleaned and capped).
2. **The guard reports.** It keeps recording to the ledger and also reports to an internal
   `ExternalCallReporter`, which wraps the optional sink, turns it off after its first failure,
   logs, and never throws into the tool call. "The guard emits nothing" is replaced by "the guard
   reports through `ExternalCallReporter`; it never writes to the workflow context itself".
3. **Workflow event**: executors pass a `WorkflowEventCallSink`; the facade maps its event to a
   new `PlanningUpdate.ExternalToolCalled(PlanningStage Stage, ExternalToolCallUpdate Update)`.
   The application treats it like `AgentTextWritten`: publish, never save.
4. **Breaking change to a public facade**: `IRiskReviewer.ReviewAsync` gains an
   `IExternalToolCallSink? callSink` parameter. The library is not yet published, so no
   overload is kept.
5. **Usage summary** `ExternalToolUsage(AgentName, Sources)` with
   `ExternalSourceUsage(SourceName, Calls, Refused, Failed, Unavailable)` is built from the
   ledger in C# and set as an optional `init` property `ExternalTools` on `TechBlueprint` and
   `RiskReview`. It is stored inside the existing jsonb columns, so there is **no EF
   migration**; older rows deserialize with `null` and show no summary.
6. **Settings** reads a host cache (`IExternalToolsStatusReader`, Application.Contracts) that
   `ExternalToolsStartupProbe` writes, mirroring `ILlmEndpointStatusReader`. No library change.

## Alternatives considered

- **Read the ledger after the step and emit all lines at once**: no new port, but the lines
  arrive only when the step ends, which fails the "while it happens" criterion.
- **Expose the ledger publicly and let the host poll it**: leaks an internal mutable type and
  ties the host to its locking.
- **A new table for run summaries**: queryable, but needs a migration and a join on every
  blueprint and risk read, for a value that is always read with its owner.
- **Recompute the summary from stored citations**: cannot know refused or failed calls.

## Consequences

- Positive: users see live, audited external calls; the summary survives restart with no
  migration; the port mirrors one newcomers already know.
- Negative: one more public type family in Abstractions and one more `PlanningUpdate` case
  every host must handle (`RunPlanningJobHandler` throws on unknown updates, so a host that
  forgets it fails loudly in tests). The summary is lost when the risk review does not complete,
  because the review itself is not stored then. The on-demand risk review passes no call sink.
- Enforcement: library unit tests for `ExternalCallTarget` and the guard's reports;
  a host test that no SSE event or response contains a result text, header name or query
  string; `.claude/rules/external-tools.md` updated by the devex-engineer.
