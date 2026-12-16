# 0040. The plan hierarchy is checked in C#, with story owners and roll-ups derived from the allocation

- **Status**: Accepted
- **Date**: 2026-12-02
- **Extends**: [ADR 0014](0014-deterministic-planning-workflow-with-csharp-allocation.md) (not
  superseded): the allocation rule is unchanged; this ADR adds structure around it.

## Context

Today a plan is a flat list of up to 60 tasks
([PlanTask](../../src/Agents/PlanForge.Agents.Abstractions/Planning/PlanTask.cs)). Product wants
it grouped like Jira: epic → story → task. Each story gets an owner and each task keeps its
assignees, and these may be different people. Each story and epic shows roll-ups (hours, task
count, unassigned count, skill-gap count, people). The Plan tab gets a filterable tree and
charts. The forces:

- The LLM is good at grouping work, but it cannot guarantee that every task is in exactly one
  story, that no story is empty, or that ids are unique (golden rule 3: the LLM proposes, C#
  decides).
- The owner must be chosen deterministically and must agree with the allocator and the capacity
  rules. The same inputs must always give the same plan (FR-3, NFR-5).
- Roll-ups must stay correct after an estimate edit, which makes a new plan version.
- The charts must follow the filters, and the UI computes no business number.
- Plans are stored as JSON beside each `PlanVersion` row, and existing plans are demo data.

## Decision

- **Shape.** We add `PlanEpic(EpicId, Title, Description)` and
  `PlanStory(StoryId, EpicId, Title, Description)` (description optional) to Agents.Abstractions, and `StoryId` to `PlanTask`. They are flat lists that point to their
  parent. `PlanProposal` and the app's `PlanContent` carry `Epics` and `Stories`. There are
  exactly three levels, and a parent is a typed id one level up, so the hierarchy cannot form a
  cycle. Task dependencies can still form a cycle, and the existing `TaskGraphValidator` checks
  for that.
- **The LLM proposes a nested tree, and C# checks the flat one.** The Task Decomposer answers
  with epics that contain stories that contain tasks. C# flattens the answer, then
  `PlanHierarchyValidator` rejects: duplicate epic, story or task keys; a task in more than one
  story; a story or task whose parent does not exist (an orphan); empty stories and epics; and
  more than the limits allow. C# numbers the ids depth-first: epics `E1..`, stories `S1.1..`
  (epic number, then story number within the epic), and tasks `T1..` across the plan, because
  task dependencies may cross stories. The bounded
  repair (one round, all errors listed) and the failure path (`TasksInvalid`, Retry) are the ones
  ADR 0014 defines. The decomposer's tool `validate_task_graph` becomes
  `validate_plan_hierarchy` and runs the same checks. `PlanningTopology.Version` goes to 4,
  because the message between the decomposer and the allocator changes shape.
- **Story owner rule.** After `CapacityAllocator` has run, `StoryOwnerSelector` picks each
  story's owner from the people assigned to that story's tasks. The owner is the person with the
  most hours in the story. A tie goes to the person with more of the story's tasks, and a further
  tie to the lowest member id (ordinal), which is the allocator's own tie-break. Owning a story
  costs no hours. So the owner always has capacity for their own work and holds at least one
  skill the story needs. A story with no assigned task has no owner. The owners are part of
  `AllocationResult` (`StoryOwners`), so every reallocation recomputes them, including an
  estimate edit and Day 5b's pins.
- **Roll-ups are computed on read and never stored.** `PlanRollupCalculator` in Application
  derives every figure from the stored tasks and allocation of a version. Each task has exactly
  one status: `Assigned`, `Unassigned` (it has no assignee for a capacity or pin reason) or
  `SkillGap` (`NoQualifiedMember`). A new version therefore always shows fresh ancestor roll-ups,
  and nothing can go stale.
- **Filtering happens in the API.** The two plan-version reads and `POST estimate-changes` take
  the optional query parameters `q`, `assignee`, `layer` and `status` (one value each). Each
  returns the plan version with the tree (each match's ancestors kept as context rows), the
  roll-ups and the chart series for the matching tasks only, so a filtered view refreshes in one
  call, also after an estimate edit. The summary totals always cover the whole plan, with the
  matched task count beside them. The assignee filter matches task assignees, not story owners.
  Expanding and collapsing nodes stays in the browser.
- **No chart package.** The four bar charts are SVG and CSS in shared presentational
  components, each with a table alternative. Chart.js was evaluated and rejected (plan §2).
- **No migration.** The plan content is `jsonb` and the table does not change. Developers
  reset their local database once. No flat plan is read or converted.

## Alternatives considered

- **Flat proposal with parent keys from the LLM**: every rule then needs a check *and* a likely
  repair round (orphans, cross-links). A nested answer makes most of those mistakes impossible to
  express, and C# still checks the rest.
- **Owner chosen by the LLM, or owner reserves coordination hours**: the LLM cannot be relied on
  to choose the same owner every time. Reserving hours would add a policy field and change the
  capacity rule of ADR 0014 for a benefit nobody has asked for. Either can be added later.
- **Filtering in the browser**: about 60 tasks would make it fast. But the charts and roll-ups
  of a filtered view would then be sums computed in TypeScript, which breaks "the UI computes no
  business number" and would give two definitions of each figure.
- **Store the roll-ups in the content JSON**: every edit path would have to refresh them, and a
  missed path would show stale numbers.
- **A data-cleanup migration for old plans**: it needs hand-written SQL in a migration file,
  which [ADR 0020](0020-ef-core-migrations-are-generated-code.md) forbids. That is not worth it
  for demo data on an unmerged branch.

## Consequences

- Positive: every hierarchy number and every owner comes from tested C#. The allocation is the
  same whatever the grouping. The charts, the tree and the summary share one calculator.
- Negative: the decomposer's answer is larger, so it uses more tokens and is more likely to need
  a repair round. Each filter change costs one request. Runs paused at checkpoint 1 under
  topology 3 must be started again. A database that is not reset fails when it reads an old plan.
- Enforcement: unit tests for `PlanHierarchyValidator` (every rule), `StoryOwnerSelector` (each
  tie-break, order independence) and `PlanRollupCalculator`. A workflow test with a fake
  `IChatClient` (invalid tree → repair → failure). Review checklist: no roll-up or chart sum in
  `src/web`.
