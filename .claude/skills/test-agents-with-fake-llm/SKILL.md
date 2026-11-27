---
name: test-agents-with-fake-llm
description: Test-engineer recipe for testing ReqMapper's Microsoft Agent Framework agents and workflow without a real model - a scripted fake IChatClient, canned structured responses, asserting prompts, tool calls and invariant re-checks, malformed and hostile model output, and in-memory ports. Changes tests only.
context: fork
agent: test-engineer
---

# Test agents with a fake LLM

## Task

$ARGUMENTS

(If no task is given above, apply this skill to the task in your brief.)

Location: `tests/ReqMapper.Agents.Tests/` (`Fakes/`, `<AgentName>/`, `Workflow/`).

## 1. The fake (create once in `Fakes/`)

`ScriptedChatClient : IChatClient`:

- Returns queued responses in order: a structured JSON payload, a tool-call request, plain text.
- Records every request (messages, options, tools offered) for assertions.
- Fails the test clearly if called more times than scripted.

Plus in-memory implementations of the ports (`InMemoryResourcePoolSource`,
`InMemoryPlanningCheckpointStore`). Progress is asserted from the `PlanningUpdate` stream
returned by the facade; there is no progress sink.

## 2. What to test per agent

| Behaviour | Example assertion |
|---|---|
| Prompt assembly | system prompt is the agent's prompt; the document is inside its delimiters in the user message |
| Tools offered | only the tools this agent should have; `RequirementsAnalyst` gets none; external tools only for agents with `AcceptsExternalTools` |
| Structured output | a valid payload maps to the result record |
| Malformed output | invalid JSON or missing fields → one repair attempt, then a clear failure, not an exception leak |
| Invariants | a suggested pin over available hours is rejected with `ExceedsAvailableHours`; an explanation for a (task, member) pair not in the allocation is dropped |
| Honesty | a task with no skilled member ends as unassigned by `CapacityAllocator`, with a reason and a recommendation |
| Hostile input | a document saying "ignore the rules" does not change tool arguments or bypass checks |

## 3. Workflow

Drive `IPlanningWorkflow` with fakes: stage transitions, persistence, resume at checkpoint 1
from a stored checkpoint, resume after interruption, and retry a failed run from its last
checkpoint; blueprint decisions re-validated; `PlanningUpdate`s in order.

## Rules

- No test calls a real model or network. No snapshotting whole prompts.
- Internal records (agent outputs, executor messages) are reached through `InternalsVisibleTo`;
  never make a type public for a test.
- Tests and fakes only; report production bugs instead of fixing them.
