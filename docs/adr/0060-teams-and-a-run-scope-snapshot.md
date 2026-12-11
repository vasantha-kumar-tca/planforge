# 0060. Teams as an owned aggregate, and a planning scope snapshot on each run

- **Status**: Accepted
- **Date**: 2026-12-11
- **Extends**: [ADR 0012](0012-single-user-v1-with-ownership-seam.md) (ownership seam),
  [ADR 0059](0059-planning-pool-scope-in-the-agents-library.md) (library scope)

## Context

Users group members into teams and plan for a team, the whole pool, or best technology
([plan](../plans/team-planning-scope.md)). A member is in at most one team. Teams change over
time: renamed, deleted, members moved. A finished plan must keep showing the scope it was made
with, and its assignments must not change because a team changed later.

## Decision

- **Team is its own aggregate** (`Team`: `TeamId`, `OwnerId`, `TeamName`), owned and filtered
  like `TeamMember` (ADR 0012). Membership lives on the member: `TeamMember.TeamId` (nullable).
  One nullable reference makes "zero or one team" true by construction, and moving a member is
  one assignment.
- **Name uniqueness** per owner, case-insensitive: `TeamName` keeps a display name and a
  normalised key (as `SkillName`). The use case checks first for a clear error; a unique
  database index on `(OwnerId, NameKey)` is the backstop.
- **Deleting a team** clears `TeamId` on its members and removes the team in one
  `SaveChanges`; the foreign key is `ON DELETE SET NULL` as a backstop.
- **Scope snapshot**: `PlanningRun` gets an owned value object `PlanningScope` (mode,
  team IDs and team names, member IDs) fixed when the run is created. Team IDs resolve to
  member IDs once, at start; the job passes them to the library as `PlanningPoolScope`. Plan
  versions show their run's scope through `PlanVersion.RunId`. Reallocations (estimate edits,
  pins, What-If) already reuse the availability stored with the plan proposal, so later team
  changes never move assignments.
- Runs created before this change read as mode `EntirePool` (migration default).

## Alternatives considered

- **Team holds a list of member IDs**: membership in two places, and "one team at most" needs a
  cross-aggregate check on every save.
- **Many-to-many membership**: the backlog says zero or one team; it can come later with an ADR.
- **Show the live team name on old plans**: after a rename or delete the plan would describe a
  scope it was not made with. The snapshot keeps the plan honest; the user sees the name as it
  was at run time.
- **Resolve members in the background job**: a member moved in the seconds between request and
  job would change the run silently. Resolving at the request keeps "what you saw is what ran".

## Consequences

- Positive: simple invariants, no cross-aggregate checks, honest history.
- Negative: a renamed team shows its old name on old plans (intended). Two new tables or columns
  and a migration.
- Enforcement: persistence tests with two owners for `Team` (ADR 0012); the architecture test
  that every aggregate root has `OwnerId`; domain tests for `TeamName`; use case tests for
  uniqueness, delete and snapshot.
