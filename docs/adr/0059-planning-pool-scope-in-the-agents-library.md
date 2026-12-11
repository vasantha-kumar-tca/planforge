# 0059. Planning pool scope in the agents library: a member selection and a blueprint strategy

- **Status**: Accepted
- **Date**: 2026-12-11
- **Extends**: [ADR 0014](0014-deterministic-planning-workflow-with-csharp-allocation.md)
  (C# decides and allocates)

## Context

The app now groups members into teams, and a user picks a planning scope before a run starts
([plan](../plans/team-planning-scope.md)): the whole pool, one or more teams, or "best
technology" (the Solution Architect ignores the pool's skills; tasks still go to the whole pool).

The agents library is a host-independent package. "Team" is an app concept: another host may
have departments, squads or none. Yet the library reads the pool itself through
`IResourcePoolSource`, at five places (Solution Architect, blueprint decision, Task Decomposer,
allocator, and the on-demand Blueprint Advisor and Swap Suggester), and it derives the
Pool-Aligned origin tag from pool holder counts. Which members count, and whether pool skills may
steer technology choice, must be decided in C#, never in prompt text.

## Decision

We add one host-neutral record to Abstractions and keep "team" out of the library:

```csharp
public enum BlueprintStrategy { PreferPoolSkills, BestTechnicalFit }

public sealed record PlanningPoolScope(IReadOnlyList<MemberId>? MemberIds, BlueprintStrategy Strategy)
{
    public static PlanningPoolScope EntirePool { get; } = new(null, BlueprintStrategy.PreferPoolSkills);
}
```

- `MemberIds` null means every member; a list means only those members. The host resolves teams
  to member IDs.
- `StartPlanning` gains `PlanningPoolScope Scope`. The library stores it in `RunContext` (the
  checkpoint's shared state), so resume, retry and the blueprint decision use the same scope
  without the host passing it again.
- `IResourcePoolSource.GetSkillSnapshotAsync` and `GetAvailabilityAsync` gain a
  `IReadOnlyList<MemberId>? memberIds` parameter. The host adapter filters in its query
  (`Where(m => ids.Contains(m.Id))`). Every pool read in the library passes the run's selection,
  so holder counts, `Pool-Aligned` tags, potential gaps and allocation all see the same members.
- `BestTechnicalFit`: the Solution Architect gets no pool tools and the prompt section that asks
  it to prefer pool skills is left out (a prompt variant chosen in C#). `OriginTagPolicy.Derive`
  takes the strategy and never returns `PoolAligned` for it (`Recommended` instead). Holder counts
  are still computed for potential gaps.
- `SwapSuggestionRequest` and `BlueprintDiscussionRequest` gain `PlanningPoolScope? Scope =
  null` (null means `EntirePool`), filled by the app from the run.
- Topology version stays 5: no executor or edge changes. `RunContext.Scope` is nullable; a
  checkpoint written before this change reads as `EntirePool`, which is what it ran with.

## Alternatives considered

- **Team in library contracts** (`TeamId`, team names on members): leaks an app concept into a
  package meant for any host, and the library would still need the member filter.
- **Host passes a pre-filtered snapshot in `StartPlanning`**: the snapshot would live in every
  checkpoint and would bypass the port the on-demand facades already use; two ways to read the
  pool.
- **Add `MemberId` to `PoolMemberSkills` and filter in the library**: `PoolMemberSkills` is built
  ad hoc in the allocator, the suggestion checker and the risk view; the change is wider for the
  same result, and the host can filter in SQL.
- **Tell the model in the prompt to ignore pool skills**: violates ADR 0014; the tag and counts
  must not depend on the model obeying.

## Consequences

- Positive: the library stays host-neutral; any host can scope a run by any grouping it has.
  Scope survives resume and retry for free.
- Negative: a breaking change to a public port and to `StartPlanning` (pre-1.0, noted in the
  Abstractions README). In best-technology mode the model names technologies without the pool
  list, so skill names rely more on the normaliser and confirmed aliases.
- Enforcement: library unit tests for `OriginTagPolicy`, the executors with a fake `IChatClient`
  (no pool tools offered in `BestTechnicalFit`, only selected members allocated), and a
  checkpoint test that an old `RunContext` without `Scope` resumes as `EntirePool`.
