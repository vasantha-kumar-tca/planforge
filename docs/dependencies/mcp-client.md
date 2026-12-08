# Dependency evaluation: MCP client

Supports [ADR 0015](../adr/0015-external-mcp-tools-through-a-host-port.md). Evaluated 2026-11-27
with the `evaluate-dependency` checklist. **Nothing has been added to any project yet.**

## Recommendation

| Package | Version | Verdict |
|---|---|---|
| ModelContextProtocol.Core | 2.4.0 | **ADOPT WITH CONDITIONS** |

```
Package: ModelContextProtocol.Core 2.4.0   Verdict: ADOPT WITH CONDITIONS
Need / alternatives: an MCP client (initialise, list tools, call tools, Streamable HTTP
  transport). Writing the JSON-RPC protocol and session handling ourselves is large and
  error-prone. McpClientTool derives from AIFunction, so tools plug into agents directly
  (https://learn.microsoft.com/agent-framework/agents/tools/local-mcp-tools).
Licence: Apache-2.0 (https://github.com/modelcontextprotocol/csharp-sdk).
Maintenance: official MCP C# SDK, maintained in collaboration with Microsoft; 2.4.0 on
  2026-11-07, 2.3.1 on 2026-11-03, 2.3.0 on 2026-10-20, 2.2.0 in August; ~60.8 M downloads;
  159 open issues (https://www.nuget.org/packages/ModelContextProtocol.Core).
Compatibility: net10.0 build.
Footprint on net10.0: Microsoft.Extensions.AI.Abstractions and
  Microsoft.Extensions.Logging.Abstractions only.
Allowed in: ReqMapper.Infrastructure only. Never in src/Agents/** (the library receives
  AIFunctions through IExternalToolSource).
Conditions: Core, not the ModelContextProtocol hosting package (we need no server or DI
  extensions). Streamable HTTP transport only in v1. Pin the Microsoft.Extensions.AI.Abstractions
  version shared by the solution. Confirm at first use that the HTTP client transport is in
  Core and how per-request timeouts are set.
```

## Re-check 2026-12-08 (Day 8)

Latest stable is **2.4.1** (nuget.org, last updated 2026-12-04), a patch release. It targets
net8.0 and netstandard2.0 and is listed as compatible with net10.0. It needs
`Microsoft.Extensions.AI.Abstractions` >= 10.11.0; the solution's pinned version must meet that.
No change in licence, owner or footprint, so the verdict stands and no new evaluation is needed.
Use 2.4.1 ([Day 8 plan](../plans/day8-external-tools.md)).

## Rejected

- **`ModelContextProtocol`** (hosting package): adds hosting and DI extensions we do not need.
- **Community clients (`mcpdotnet`, `McpSdk.Client`)**: superseded by or unrelated to the
  official SDK.
