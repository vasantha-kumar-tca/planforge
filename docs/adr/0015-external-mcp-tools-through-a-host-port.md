# 0015. External MCP tools, supplied by the host through a port

- **Status**: Accepted (gate 1, 2026-11-27); superseded in part by [ADR 0046](0046-external-tools-open-one-mcp-session-per-agent-step.md)
- **Date**: 2026-11-27
- **Extends**: [ADR 0002](0002-reusable-agents-library.md),
  [ADR 0010](0010-openai-compatible-endpoints-with-per-agent-models.md) (neither superseded)

## Context

Some agents would give better answers with facts they do not have: current documentation for a
technology the Solution Architect chooses, or lifecycle data the Gap & Risk Reviewer could flag.
Model Context Protocol (MCP) servers expose such tools. MAF agents in .NET use them through the
official MCP C# SDK: `McpClient.ListToolsAsync()` returns `McpClientTool`s, which are
`AIFunction`s ([MAF MCP tools](https://learn.microsoft.com/agent-framework/agents/tools/local-mcp-tools)).
But an MCP server is a third party: its results can contain instructions, it can be slow or
down, and every argument an agent sends leaves the machine. The library must stay
host-independent and may not reference the MCP SDK ([agents-library rules](../../.claude/rules/agents-library.md)).
The Requirements Analyst must stay tool-less (NFR-4).

## Decision

- **The host owns MCP; the library sees `AIFunction`s.** A new port in Abstractions,
  `IExternalToolSource.GetToolsAsync(agentName)`, returns
  `ExternalTool(SourceName, AIFunction, AllowedUrlHosts)` items. ReqMapper's adapters
  `McpServerCatalog` and `McpExternalToolSource` live in
  `ReqMapper.Infrastructure/Agents/ExternalTools/` (with the other port adapters, ADR 0002) and
  are the only code that uses `ModelContextProtocol.Core`
  ([evaluation](../dependencies/mcp-client.md)). Without a
  registration the library uses `NoExternalToolSource` (Null Object), so MCP is off by default.
- **The library decides which agents may take external tools.** `AgentDescriptor` gains
  `AcceptsExternalTools`. v1: Solution Architect and Gap & Risk Reviewer only. The library never
  asks the port for any other agent, and startup validation fails if configuration grants tools
  to one of them. The Requirements Analyst, Task Decomposer, Resource Matcher, What-If Parser,
  Skill Alias Suggester and Presentation agents never get them.
- **v1 server: Microsoft Learn MCP only.** `https://learn.microsoft.com/api/mcp` (free, no
  key, read-only), with `microsoft_docs_search` and `microsoft_docs_fetch` allow-listed for the
  Solution Architect and the Gap & Risk Reviewer. It is the only server we configure, test and
  document for v1; it stays off until configured. Context7 is not used.
- **Configuration and allow-list (host).** `ExternalTools:Servers:<Name>` with `Url`
  (Streamable HTTP only in v1; stdio servers are rejected by validation), optional
  `ApiKeyHeader` (the key comes from user secrets or environment variables, never
  `appsettings*.json`, never logged), `ConnectTimeout`, `AllowedUrlHosts` (bare host names,
  `learn.microsoft.com` for Microsoft Learn), and `Agents:<AgentName>: [tool names]`. Only
  listed tools reach the listed agents; a listed tool the server does not offer is logged at
  startup. A hosted service connects and lists tools once at startup; the health check reports
  the cached result. Startup fails if an agent granted external tools has no tool-calling
  endpoint in its `Llm` chain (ADR 0010), even when its `AgentDescriptor` says
  `RequiresToolCalling: false` (the Gap & Risk Reviewer has no in-process tools).
- **Results are untrusted data.** The library wraps every external tool in
  `ExternalToolGuard` (a `DelegatingAIFunction`). It names the tool `<source>_<tool>`, rejects
  names that clash with in-process tools, caps argument and result length, applies a per-call
  timeout, limits calls per agent step, and returns the result inside a delimited block marked
  as external data. It also restricts URL arguments: any string argument that parses as an
  absolute URI must use `https` and a host on the tool's `AllowedUrlHosts` (exact,
  case-insensitive), or the guard returns an error result without calling the server. So the
  LLM cannot make `microsoft_docs_fetch` request a page outside `learn.microsoft.com`. A
  failure or timeout becomes a short tool error result, so the agent goes on without it;
  caller cancellation still propagates. Each call (tool, outcome, URLs in the result) is
  recorded in the `ExternalToolCallLedger` that `AgentStepRunner` creates per agent step, and in
  an OpenTelemetry activity (source, tool, duration, argument length; full arguments only at
  Debug level). The guard emits no events: after the agent call, `AgentStepRunner` reads the
  ledger, and if any call failed the agent's executor emits one `PlanningWarningEvent` for the
  step, which the facade maps to `StepWarning(Stage, ExternalToolsUnavailable, …)`.
- **Nothing external is trusted for correctness.** MCP results never set a tag, a pool count,
  an estimate sum or an assignment; those stay C#. An agent may cite an `ExternalReference`;
  the verifier keeps it only if that tool was called in the same agent step and the cited URL
  appears in a result from that call.
- **No names leave through tools.** Agents that accept external tools receive member IDs and
  skill counts, never display names; the UI resolves names.

## Alternatives considered

- **The library references the MCP SDK**: a third-party SDK in every host's dependency graph
  and server configuration inside the library; breaks the boundary in ADR 0002.
- **A library-owned tool contract instead of `AIFunction`**: the host would have to adapt every
  MCP tool by hand; `AIFunction` is already the Microsoft.Extensions.AI standard the library
  uses.
- **MAF's provider-hosted MCP tool**: runs the call on the model provider's side; not available
  on all OpenAI-compatible endpoints and outside our guard.
- **Stdio servers in v1**: many community servers run with `npx`, which downloads and runs code
  on the user's machine; deferred until a server needs it.
- **Deterministic C# adapters for facts that must be right** (for example lifecycle dates):
  preferred when the fact drives a check; MCP is for advisory context. End-of-life checks come
  after v1 as such a port, not as an MCP server.
- **Context7 as a second v1 server**: broader library docs, but a third-party hosted backend
  sees the queries and its terms and limits need review; not needed for the v1 demo.

## Consequences

- Positive: agents can use public documentation without new library dependencies; hosts choose
  servers by configuration; a down server never fails a plan.
- Negative: queries the LLM writes (possibly with words from the digest) go to third parties;
  prompt injection through results is contained, not impossible. NFR-6 must say so. Results vary
  over time, so explanations citing them are not reproducible.
- Follow-up: a terms review of the Microsoft Learn MCP server (use, rate limits) before Day 8.
  It also confirms that `microsoft_docs_fetch` only fetches learn.microsoft.com URLs, so the
  guard's host allow-list matches the server's own limit.
- Enforcement: `DependencyRuleTests` (no `ModelContextProtocol*` in `src/Agents/**`); unit tests
  for `ExternalToolGuard` (timeout, caps, clash, URL host allow-list, error result,
  cancellation) and for the descriptor rule; startup validation tests; review checklist item on
  keys.
