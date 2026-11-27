---
name: design-user-flow
description: UX-designer skill that starts a feature's UX spec in docs/ux/<feature>.md from the standard template (creating docs/ux/ for the first UI feature) - the user role from the backlog item, jobs to be done, the journey and screen map as Mermaid, entry and exit points, the human checkpoints, and error and recovery paths. Use first for any feature with UI, before create-wireframe.
context: fork
agent: ux-designer
---

# Design a user flow

## Task

$ARGUMENTS

(If no task is given above, apply this skill to the task in your brief.)

## Steps

1. Read the backlog item, the plan (especially §3 Contracts) and `docs/product/blueprint.md`.
   Find the module this feature belongs to (Resource Pool Manager, Guided Planning Wizard,
   What-If chat, Executive Deck).
2. Read `docs/ux/` for specs of neighbouring features, so routes and navigation stay consistent.
   If `docs/ux/` does not exist yet, this is the first UI feature: create the folder with this
   spec, and create `docs/ux/design-system.md` with `define-design-system`.
3. Create or update `docs/ux/<feature>.md` with the template below. This skill fills sections
   1 to 4; `create-wireframe` fills section 5 and the checklist.
4. Take the user role from the backlog item. If it is not there, list it under section 7 as an
   open question; never invent personas.
5. If the flow passes a workflow checkpoint, show what the user reviews and can change, and
   what happens next. Checkpoint 1: tech blueprint review, approved or rejected. Checkpoint 2:
   plan version 1 on the allocation board; every applied change creates a new version.
6. Every failure in the contract's ProblemDetails cases gets a recovery path: what the user
   sees and what they can do next. No dead ends.

## UX spec template (one file per feature)

````
# UX spec: <feature>

- **Status**: Draft | Approved (Gate 1) | Reviewed (ux-review APPROVE)
- **Plan**: <backlog item title>; contract in the plan's §3
- **Module**: <blueprint module>

## 1. Users and jobs
- User role: <from the backlog item, e.g. delivery lead preparing a staffing plan; else an open question>
- Jobs to be done: "When <situation>, I want to <action>, so I can <outcome>."

## 2. Journey
```mermaid
flowchart LR
    Entry["Entry: <link, route or previous step>"] --> S1["Screen: ..."]
    S1 --> C1{{"Checkpoint: approve?"}}
    C1 -- approve --> S2["Screen: ..."]
    C1 -- change --> S1
    S2 --> Exit["Exit: ..."]
```

## 3. Screen map
| Screen | Route | Page component | Purpose |
|---|---|---|---|

## 4. Errors and recovery
| Situation (API status / case) | What the user sees | What they can do |
|---|---|---|

## 5. Screens
(one block per screen, from create-wireframe)

## 6. Acceptance checklist
(from create-wireframe)

## 7. Open questions
````

## Rules

- Routes follow `features/<feature>/` lazy routes; one routed page per screen.
- Name screens and steps in the domain's words. No invented features beyond the backlog item.
- Long-running agent steps show progress and can be left and resumed if the plan supports it;
  say so explicitly if it does not.
