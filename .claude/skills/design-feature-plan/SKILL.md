---
name: design-feature-plan
description: Solution-architect skill that produces the ReqMapper implementation plan for a backlog item - goal, design per project with patterns, data and API contracts, flow, tests, an ordered work breakdown with an owning subagent per step, risks and ADRs. Required before any feature is built.
context: fork
agent: solution-architect
---

# Design a feature plan

## Task

$ARGUMENTS

(If no task is given above, apply this skill to the task in your brief.)

## Steps

1. Read the backlog item and its acceptance criteria. Read `docs/architecture.md`, the related
   ADRs and the code in the affected area.
2. Design the smallest change that satisfies every acceptance criterion and fits the existing
   structure.
3. Return the plan below as your final message. Write ADRs (`write-adr`) for significant
   decisions and run `evaluate-dependency` for any new package before proposing it.

## Plan format

```
# Plan: <backlog item title>

## 1. Goal
One paragraph in user terms, plus the acceptance criteria it satisfies.

## 2. Design (per project; one line of responsibility per type)
- ReqMapper.Domain: ...
- ReqMapper.Application: ...
- ReqMapper.Infrastructure: ...
- ReqMapper.Api: ...
- ReqMapper.Agents.*: ...
- src/web: ...
Patterns used and why (e.g. Strategy for skill matching because ...).

## 3. Contracts
- New/changed ports and public library APIs: C# signatures.
- DTOs: fields and types.
- Endpoints: METHOD /route → status codes, request/response shape, ProblemDetails cases.
- Angular models: interfaces mirroring the DTOs.

## 4. Flow
Numbered call sequence (or a Mermaid sequence diagram) for the main scenario and one failure.

## 5. Tests
Behaviours to cover per test project, including edge cases.

## 6. Work breakdown (ordered; each small enough to review alone)
0. [ux-designer · design-user-flow/create-wireframe] docs/ux/<feature>.md  before Gate 1 (UI work only)
1. [backend-dev · add-domain-model] ...
2. [backend-dev · add-persistence] ...
3. [ai-agent-engineer · add-agent-tool] ...
4. [frontend-dev · add-angular-feature] ...  (parallel with 3: depends on contract §3 and the UX spec)
5. [test-engineer · write-backend-tests] ...

## 7. Risks and open questions

## 8. ADRs written
- docs/adr/NNNN-....md (Proposed)
```

## Quality bar

- Every acceptance criterion maps to at least one work item and one test.
- Every step names exactly one owner agent and the skill it should use.
- A feature with UI has a `ux-designer` step, and §3 lists the fields the screens need; gaps
  found by ux-designer go back into §3.
- No new project, package or cross-layer reference without an ADR.
- No speculative abstractions: each interface has a reason (a port, a test seam, or more than
  one implementation now).
