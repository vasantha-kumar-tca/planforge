---
name: design-feature-plan
description: Use when writing or revising the implementation plan for a backlog item (design, contracts, UX, tests, work breakdown, ADRs).
---

# Design a feature plan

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
- PlanForge.Domain: ...
- PlanForge.Application.Contracts: ...
- PlanForge.Application: ...
- PlanForge.Infrastructure: ...
- PlanForge.Api: ...
- PlanForge.Agents.*: ...
- src/web: ...
Patterns used and why (e.g. Strategy for skill matching because ...).

## 3. Contracts
- New/changed ports and public library APIs: C# signatures.
- DTOs: fields and types.
- Endpoints: METHOD /route → status codes, request/response shape, ProblemDetails cases.
- Angular models: interfaces mirroring the DTOs.

## 4. Flow
Numbered call sequence (or a Mermaid sequence diagram) for the main scenario and one failure.

## 5. UX (UI work only; or link docs/ux/<feature>.md)
Flow and screen map (design-user-flow), ASCII wireframe per screen (create-wireframe), empty/
loading/error/populated states, keyboard and focus order, WCAG 2.2 AA notes, UX copy, new tokens
(define-design-system).

## 6. Tests
Behaviours to cover per test project, including edge cases.

## 7. Work breakdown (ordered; grouped per owner, one brief each; each step ships its tests)
1. [developer · add-domain-model] ...
2. [developer · add-persistence] ...
3. [developer · add-agent-tool] ...
4. [developer · add-angular-feature] ...  (parallel with 1-3: depends on contract §3 and §5)

## 8. Risks and open questions

## 9. ADRs written
- docs/adr/NNNN-....md (Proposed)
```

## Quality bar

- Every acceptance criterion maps to at least one work item and one test.
- Every step names the owner `developer` and the skill it should load. Keep the plan ≤15 KB.
- A feature with UI has §5, and §3 lists every field the screens show.
- No new project, package or cross-layer reference without an ADR.
- No speculative abstractions: each interface has a reason (a port, a test seam, or more than
  one implementation now).
