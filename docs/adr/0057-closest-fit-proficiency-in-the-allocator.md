# 0057. Closest-fit proficiency in the allocator

- **Status**: Accepted
- **Date**: 2026-12-10
- **Extends**: [ADR 0014](0014-deterministic-planning-workflow-with-csharp-allocation.md), amending
  its candidate order (task order, pins, split rule and determinism are unchanged).

## Context

The deterministic `CapacityAllocator` orders the qualified members for a task by fewest
qualifications (specialists first), then most free hours, then member id
([plan §4.3](../plans/agentic-architecture.md#43-the-allocation-rule-deterministic-adr-0014)).
It ignores *how far above* the task's `MinimumProficiency` a member is. A senior can therefore be
given simple work and be unavailable later for work only a senior can do, which leaves more
tasks unassigned. Staffing practice for this is the least-qualified-capable (best fit by
proficiency) rule: give the task to the person whose level is closest to what it needs.

The allocator stays a greedy heuristic. It is not an optimum; solver-based allocation is out
of scope for v1.

## Decision

Among the qualified members for a task, candidates are ordered by:

1. **Smallest proficiency gap**: the member's held proficiency in the task's skill minus the
   task's `MinimumProficiency`. Held proficiency is the highest across the confirmed alias group.
2. Fewest qualifications (specialists first, unchanged).
3. Most free hours (unchanged).
4. Member id, ordinal (unchanged).

The rule is always on, with no setting. Closest fit ranks before specialists-first. Unchanged:
task order (fewest qualified first, then larger, then id), pins first and never re-routed,
whole task before split, the split rule and minimum portion, all or nothing, and determinism.

It applies to new runs and new plan versions only. Saved plan versions are not re-allocated.

## Alternatives considered

- **Highest proficiency first**: uses up seniors on simple work, so more tasks end unassigned
  later. Not chosen.
- **A per-task switch**: more surface to explain and test for no clear user need. Not chosen.
- **A policy setting (on/off)**: one more setting to test and explain, and an "off" mode that
  gives worse plans. Not chosen.
- **Closest fit after specialists-first**: the fewest-qualifications tie-break would hide the
  proficiency gap in most pools. Not chosen.

## Consequences

- Positive: seniors stay free for work only they can do; the order stays deterministic and
  explainable in one sentence.
- Negative: still greedy, so some pools allocate worse than an optimum. A plan re-run from the
  same inputs can differ from an older saved version, because old versions are not re-allocated.
- Later: years of experience per member and per skill are planned as a tie-break after
  proficiency (separate backlog item). Not part of this decision.
- Enforcement: unit tests on `CapacityAllocator` (gap order, alias group maximum, rank before
  specialists-first, shuffled input gives the same result) and the review checklist.
