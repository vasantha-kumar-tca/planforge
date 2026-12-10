# 0058. Years of experience as an allocator tie-break

- **Status**: Accepted
- **Date**: 2026-12-10
- **Extends**: [ADR 0057](0057-closest-fit-proficiency-in-the-allocator.md), adding two steps to
  its candidate order. Everything else in ADR 0057 and
  [ADR 0014](0014-deterministic-planning-workflow-with-csharp-allocation.md) is unchanged.

## Context

The resource pool now records years of experience: one optional total per member and one optional
value per member skill ([plan](../plans/years-of-experience.md)). Blank means "not recorded".
Existing members have no values.

The `CapacityAllocator` orders the qualified members of a task by smallest proficiency gap,
fewest qualifications, most free hours, then member id (ADR 0057). When two members are equal on
gap and qualifications, free hours decide, and at the start of a plan free hours are often equal
too, so the member id decides. The id is a GUID: the choice is stable but means nothing to a
delivery manager. The user wants equally qualified people chosen predictably, and veterans kept
free for work only they can do, the same reasoning as closest fit in ADR 0057.

Proficiency must stay the only qualifier: years never make someone qualified or unqualified,
and there is no minimum years on a task.

## Decision

We order the qualified members for a task by:

1. Smallest proficiency gap (ADR 0057).
2. Fewest qualifications (specialists first).
3. **Fewest skill years**: the member's years in the task's skill.
4. **Fewest total years**: the member's total years of experience.
5. Most free hours.
6. Member id, ordinal.

Rules for steps 3 and 4:

- A **known value ranks before an unknown one** (not recorded). A recorded member can be
  reasoned about; an unknown one might be the veteran we want to keep free. Among known values,
  fewer years come first. Two unknown values are equal and fall through to the next step.
- **Skill years use the alias group** (ADR 0013), like held proficiency. Take the member's skill
  entries whose key counts as the task's skill and whose proficiency equals the held (highest)
  proficiency. The skill years are the **largest known years among those entries**; unknown when
  none of them has years. Example: `.NET` 4 with 6 years and `C#` 4 with 3 years, in one group,
  give 6 years at level 4. The largest is chosen because the member has at least that much
  experience at that level; it is independent of entry order, so the result stays deterministic.
- Years are whole numbers from 0 to the configured maximum (`PlanningPolicy:MaximumYearsOfExperience`,
  50). The host validates them; the library only rejects negative values as an invalid request.

The rule is always on, with no setting. It applies to new runs and new plan versions; saved plan
versions are not re-allocated. Pools stored in older plan versions have no years, so every value
there is unknown and the order there is exactly ADR 0057's.

The years travel through the agents library's own contract records as optional members
(`MemberAvailability.YearsOfExperience`, `SkillLevel.YearsOfExperience`, both `int?`, default
`null`), so the library still knows nothing about the app's types.

## Alternatives considered

- **Years as a qualifier (task minimum years)**: changes who can do a task, needs task data the
  Task Decomposer does not produce, and moves judgement into an LLM estimate. Out of scope by user
  decision.
- **More years first**: gives tied work to the most experienced person, the opposite of keeping
  veterans free. Not chosen.
- **Unknown years as 0**: an unrecorded veteran would be treated as a newcomer and be used up
  first; it also hides the difference between "0 years" and "not recorded". Not chosen.
- **Years before specialists-first**: would let years override specialisation, which the user
  ruled out (years are a tie-break only).
- **Smallest years in the alias group**, or the years of the first entry: the smallest
  understates experience at the held level; the first depends on entry order. Not chosen.

## Consequences

- Positive: ties are broken by something a delivery manager can see and change in the Resource
  Pool, so the demo can show the rule; seniors stay free for harder work.
- Negative: two more steps to explain. A pool with few recorded years behaves as before, so the
  effect shows only after years are entered. Still a greedy heuristic, not an optimum.
- Later: swap suggestions, risk findings and prompts do not use years yet; adding them needs
  its own decision.
- Enforcement: `CapacityAllocator` unit tests (each step in order, unknown after known, alias
  group rule, years never override gap or specialisation, shuffled input gives the same result)
  and the review checklist.
