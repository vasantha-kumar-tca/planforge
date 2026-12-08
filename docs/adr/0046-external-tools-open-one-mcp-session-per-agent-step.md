# 0046. External tools open one MCP session per agent step and report unavailable sources

- **Status**: Accepted (gate 1, 2026-12-08)
- **Date**: 2026-12-08
- **Supersedes in part**: [ADR 0015](0015-external-mcp-tools-through-a-host-port.md), two
  parts only: the return type of `IExternalToolSource.GetToolsAsync`, and "a hosted service
  connects and lists tools once at startup". Everything else in ADR 0015 stands (host port,
  `ExternalToolGuard`, ledger, citation check, Streamable HTTP only, no MCP in `src/Agents/**`).
  When this ADR is accepted, ADR 0015's status becomes "Superseded in part by 0046".

## Context

ADR 0015 lets the Solution Architect and the Gap & Risk Reviewer use tools from remote MCP
servers (v1: Microsoft Learn) through the host port `IExternalToolSource`. It planned one MCP
session opened at startup and reused for every call, and a port that returns only a list of
tools.

Building Day 8 (FR-18) showed three problems with that:

1. **A server that is down at startup gives the library nothing to warn about.** The port
   returns an empty list, which looks the same as "no tools configured". Acceptance criterion 3
   needs one "external tools unavailable" warning per affected step, so the library must learn
   that a configured source could not be reached.
2. **A long-lived session goes stale.** Planning runs can pause for hours at the blueprint
   review. A Streamable HTTP session can expire on the server, and reconnect logic inside a
   shared singleton is hard to test and to explain.
3. **Microsoft says the tool list may change.** The Learn MCP developer reference says clients
   should list tools every time they initialise, because "the list and the tools may change"
   ([developer reference](https://learn.microsoft.com/training/support/mcp-developer-reference)).

## Decision

- `IExternalToolSource.GetToolsAsync(agentName, ct)` returns an `ExternalToolSet`: the tools
  it could provide, plus the names of configured sources it could not reach. The set is
  `IAsyncDisposable`; `AgentStepRunner` disposes it when the step ends.
- The Infrastructure adapter `McpExternalToolSource` opens one MCP client per configured server
  for each agent step that asks for tools, lists the tools (bounded by `ConnectTimeout`),
  keeps only the allow-listed ones, and closes the clients when the set is disposed. A server
  that fails to connect or list is reported in `UnavailableSources`; it never throws, except
  for cancellation.
- The startup hosted service becomes a **probe**: it connects once, logs which allow-listed
  tools each server offers or lacks, caches that status for the later settings page, and never
  blocks or fails startup. Configuration errors still fail startup through options validation.
- `NoExternalToolSource` returns an empty set with no unavailable sources.

## Alternatives considered

- **Keep the startup session (ADR 0015 as written)**: needs reconnect and expiry handling in a
  singleton, and cannot tell "down" from "not configured" without a second port member. Rejected
  for the stale-session risk and the extra state.
- **Add a separate `IExternalToolStatus` port**: the library would ask twice and the two answers
  could disagree. Rejected: one call returning one set is simpler and atomic.
- **Let tool calls fail and infer unavailability from errors**: an unreachable server would only
  show up if the model chose to call a tool. Rejected: the warning would depend on LLM
  behaviour.

## Consequences

- Positive: each step sees the server's current tools; no session outlives a step; the
  warning is deterministic; the adapter is easy to test with a substituted `McpServerCatalog`.
- Negative: each external-tool step pays a connect and list round trip (two at most per
  Solution Architect step pair, one per risk review); a down server costs up to
  `ConnectTimeout` (10 s default) per step before the step continues without it.
- Later: the settings-page connection status (deferred follow-up) reads the probe's cached
  status; it does not need a new port.
- Enforcement: `DependencyRuleTests` (no `ModelContextProtocol*` outside Infrastructure);
  unit tests for `AgentStepRunner` disposal and the unavailable-source warning; review checklist.
