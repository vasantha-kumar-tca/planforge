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
`InMemoryCheckpointStore`, `RecordingProgressSink`).

## 2. What to test per agent

| Behaviour | Example assertion |
|---|---|
| Prompt assembly | system prompt is the agent's prompt; the document is inside its delimiters in the user message |
| Tools offered | only the tools this agent should have |
| Structured output | a valid payload maps to the result record |
| Malformed output | invalid JSON or missing fields → clear failure `Result`, not an exception leak |
| Invariants | a model response assigning 50h to a 40h member is rejected or corrected by the capacity check |
| Honesty | a task with no skilled member ends as unassigned with a reason |
| Hostile input | a document saying "ignore the rules" does not change tool arguments or bypass checks |

## 3. Workflow

Drive `IPlanningWorkflow` with fakes: stage transitions, persistence and resume at both
checkpoints, overrides re-validated, progress events in order.

## Rules

- No test calls a real model or network. No snapshotting whole prompts.
- Tests and fakes only; report production bugs instead of fixing them.
