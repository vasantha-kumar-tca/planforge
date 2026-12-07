---
paths:
  - "src/Agents/ReqMapper.Agents/ExternalTools/**"
  - "src/Agents/ReqMapper.Agents/Agents/**"
  - "src/App/ReqMapper.Infrastructure/Agents/**"
  - "src/App/ReqMapper.Api/appsettings*.json"
  - "tests/ReqMapper.Agents.Tests/ExternalTools/**"
  - "tests/ReqMapper.Infrastructure.Tests/Agents/**"
---

The `ExternalTools` and `tests/.../ExternalTools` paths are for planned code; they do not exist yet.

# External tools (MCP, ADR 0015)

## Library: `ExternalTools/ExternalToolGuard`

`ExternalToolGuard` (a `DelegatingAIFunction`) wraps every external tool. It:

- names the tool `<source>_<tool>` and rejects names that clash with in-process tools;
- caps argument and result length;
- applies a per-call timeout and a per-agent-step call budget;
- accepts URL arguments only over `https` and only to hosts in `AllowedUrlHosts` (exact,
  case-insensitive; an empty list rejects every URL);
- returns results in a delimited block marked as external;
- turns a failure or timeout into a tool error result and records it in the step's
  `ExternalToolCallLedger`, so the run continues; the guard itself emits nothing;
- lets caller cancellation propagate;
- logs and traces each call (full arguments only at Debug level).

`AgentStepRunner` creates one ledger per agent step. After the agent call it reads the ledger.
If any external call failed, the executor emits one warning per step through its workflow
context, which the facade maps to `StepWarning`. Citation verifiers read the same ledger.

What external results may do:

- A verifier keeps an `ExternalReference` only if its tool was called in the same agent step and
  the URL appeared in that call's result.
- External results never set a tag, pool count, estimate sum or assignment.

## Host: configuration and startup checks

`ModelContextProtocol*` lives only in Infrastructure, code in `Infrastructure/Agents/ExternalTools/`
(`McpServerCatalog`, `McpExternalToolSource`, `ExternalToolsOptions` and its validator).

Only Streamable HTTP servers configured under `ExternalTools:Servers:<Name>` (`Url`, optional
`ApiKeyHeader` (a secret, never logged), `ConnectTimeout`, `AllowedUrlHosts`,
`Agents:<AgentName>: [tools]`). v1 has one server, Microsoft Learn, and the feature is off until
configured. Startup fails when:

- `ExternalTools` names an unknown agent, or an agent whose `AgentDescriptor` does not accept
  external tools;
- it grants tools to an agent with no `ToolCalling: true` profile in its `Llm` chain, even if
  the agent does not require tool calling (GapRiskReviewer);
- a server `Url` is missing or not `http`/`https` (so stdio fails), or an `AllowedUrlHosts`
  entry contains a scheme or path.

A listed tool the server does not offer is only logged. The `Llm` startup checks are in the
`configure-llm-provider` skill.
