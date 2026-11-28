# Dependency evaluation: Microsoft Agent Framework (agents and workflows)

Supports [ADR 0014](../adr/0014-deterministic-planning-workflow-with-csharp-allocation.md).
Evaluated 2026-11-27 with the `evaluate-dependency` checklist. **Nothing has been added to any
project yet.** Microsoft Agent Framework is already the chosen agent framework
([blueprint](../product/blueprint.md), [agent-framework rules](../../.claude/rules/agent-framework.md));
this note pins what the workflow design needs.

## Recommendation

| Package | Version | Verdict |
|---|---|---|
| Microsoft.Agents.AI | 1.28.0 | **ADOPT WITH CONDITIONS** |
| Microsoft.Agents.AI.Workflows | 1.28.0 | **ADOPT WITH CONDITIONS** |

```
Package: Microsoft.Agents.AI.Workflows 1.28.0   Verdict: ADOPT WITH CONDITIONS
Need / alternatives: executors, typed edges, fan-out/fan-in, RequestPort (human in the loop),
  superstep checkpoints and streaming events. A hand-written state machine would re-implement
  checkpoint serialisation and request routing.
Licence: MIT (Microsoft, https://www.nuget.org/packages/Microsoft.Agents.AI.Workflows).
Maintenance: Microsoft; 1.28.0 on 2026-11-06, stable (not preview); ~5.6 M downloads.
Compatibility: net8.0, net9.0, net10.0, netstandard2.0 builds.
Footprint: Microsoft.Agents.AI and .Abstractions 1.28.0, Microsoft.Extensions.AI and
  .Abstractions >= 10.11.0, Microsoft.Extensions.VectorData.Abstractions >= 10.10.0,
  OpenTelemetry.Api >= 1.18.0, Logging/DI abstractions >= 10.0.13.
Allowed in: Referenced only by Agents and Agents.Presentation (and their tests); other projects
  receive it transitively and use none of its types. The test checks direct PackageReferences
  and types used. No PrivateAssets: the packed library carries MAF as a NuGet dependency. (The
  deck is a MAF Agent Skill; the facade maps MAF events to library contract records, so
  Application never sees MAF types.)
Conditions: one Microsoft.Extensions.AI* version across the solution (11.0.1 per ADR 0010
  satisfies >= 10.11.0; central transitive pinning is on). Spike before Day 4: exact names of
  the fan-in edge method, the JSON checkpoint store type taken by CheckpointManager.CreateJson,
  the ResumeStreamingAsync signature, and that RequestPort requests survive a JSON checkpoint
  round trip. Give every ChatClientAgent a stable Id (the AgentNames constant) so checkpoints
  can be resumed (https://learn.microsoft.com/agent-framework/workflows/checkpoints).
```

**Version note (2026-11-27, Day 1 plan)**: the `Microsoft.Extensions.AI*` family is pinned at
10.11.1 rather than 11.0.1 (it still satisfies >= 10.11.0); see
[day1-foundation-packages.md](day1-foundation-packages.md).

`Microsoft.Agents.AI` 1.28.0 (MIT, 2026-11-06, ~14.3 M downloads) brings `ChatClientAgent`; same
conditions and boundary. The rule is one family, `Microsoft.Agents.AI*`, allowed in
`ReqMapper.Agents` and `ReqMapper.Agents.Presentation`; each project references only the
packages it uses (Presentation is not expected to need `.Workflows`).

Docs relied on: [edges](https://learn.microsoft.com/agent-framework/workflows/edges),
[human in the loop](https://learn.microsoft.com/agent-framework/workflows/human-in-the-loop),
[checkpoints](https://learn.microsoft.com/agent-framework/workflows/checkpoints),
[events](https://learn.microsoft.com/agent-framework/workflows/events),
[state](https://learn.microsoft.com/agent-framework/workflows/state).
