---
name: add-agent-tool
description: AI-agent-engineer recipe for a deterministic C# tool in the ReqMapper agents library - pure logic class (capacity, hours, skill fit, over-allocation), a thin AIFunction adapter with argument validation and structured results, registration, and exhaustive unit tests. Use whenever an agent needs something that must be correct.
context: fork
agent: ai-agent-engineer
---

# Add a deterministic agent tool

## Task

$ARGUMENTS

(If no task is given above, apply this skill to the task in your brief.)

Tools are how ReqMapper keeps its "zero-hallucination capacity control" promise: the model
proposes, C# computes and checks (ADR 0014). The logic lives in its area folder
(`src/Agents/ReqMapper.Agents/Matching/`, `Allocation/`, `Tasks/`, `Risk/` ...); the thin
`AIFunction` adapter lives in `src/Agents/ReqMapper.Agents/Tools/`. The verifier after the agent
re-checks the same rules, so a tool is a help for the model, never the only check. External
(MCP) tools are not built here: they come from the host through `IExternalToolSource`.

## 1. The logic (pure, no MAF types)

```csharp
internal interface ICapacityCalculator
{
    CapacityCheck Check(PoolMember member, IReadOnlyList<TaskAssignment> existing, TaskEstimate candidate);
}

internal sealed class CapacityCalculator : ICapacityCalculator { ... }
```

- Inputs and outputs are library contract records. No I/O, no clock (take `TimeProvider` if
  dates matter), no randomness, no LLM.
- Results explain themselves: `CapacityCheck(bool Fits, decimal RemainingHours, string Reason)`.
- Use `decimal` hours, never `double`, for capacity arithmetic, and never round them.

## 2. The adapter (what the model sees)

`<Area>ToolFunctions.cs` exposes the logic as `AIFunction`s (via `AIFunctionFactory.Create` or
the current MAF equivalent; check the docs for the pinned version):

- A clear name (`check_capacity`) and a description written for the model: when to call it,
  what each parameter means, what it returns.
- Validate every argument (unknown member ID, negative hours) and return a structured error
  the model can act on; never throw raw exceptions to the model.
- Keep it thin: parse → call logic → map result.

## 3. Registration

Register the logic interface and the adapter with `TryAdd*` in `AddReqMapperAgents`. Give the
tool only to the agents that need it (the Requirements Analyst never gets a tool), and set
`RequiresToolCalling` in that agent's `AgentDescriptor`.

## 4. Tests: `tests/ReqMapper.Agents.Tests/<Area>/` and `tests/ReqMapper.Agents.Tests/Tools/`

Exhaustive: exactly at capacity, one hour over, zero capacity, multiple existing assignments,
multi-skilled members, unknown IDs, invalid arguments through the adapter. Use
`[Theory]` with readable data. These tests are the proof behind the demo, so names must read as
rules: `Assignment_that_exceeds_weekly_capacity_by_one_hour_does_not_fit`.

## Verify

Build and tests green.
