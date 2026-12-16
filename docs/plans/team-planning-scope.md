# Plan: Teams in the Resource Pool, and a planning scope chosen before a run

## 1. Goal

A delivery manager groups pool members into teams (each member in zero or one team), sees and
filters members by team, and before starting a planning run chooses who the plan is for:
**Entire pool** (today), **Teams** (only the picked teams' members shape the blueprint and get
tasks) or **Best technology** (the blueprint ignores the pool's skills; tasks still go to the
whole pool, gaps show who to hire or upskill). The scope is fixed per run and every plan version
shows it, as it was at run time.

Covers Item A AC1-6 and Item B AC1-7. Decisions: AC B3, a picked team with no members blocks the
start (checkbox disabled in the UI, `422` from the API), because a run that can assign nothing
wastes an LLM run and teaches nothing. AC B7, the scope is a snapshot (ADR 0060).

## 2. Design

- **PlanForge.Domain** (`ResourcePool/`): `Team` aggregate (`TeamId`, `OwnerId`, `TeamName`;
  `Create`, `Rename`). `TeamName` value object (trimmed display name + case-insensitive `Key`,
  max `ResourcePoolLimits.MaxTeamNameLength` = 60, blank rejected). `TeamMember.TeamId?` and
  `AssignToTeam(TeamId?)`. `Planning/PlanningScope` value object (`PlanningScopeMode` {
  EntirePool, Teams, BestTechnology }, team IDs + names, member IDs; `Teams` mode needs at least
  one team and one member). `PlanningRun.Scope`, set at creation.
- **Application.Contracts**: `ITeamRepository` (list with member counts, find, name-key exists,
  add, remove); `ITeamMemberRepository` gains `ListByTeamAsync` and `ListByIdsAsync`.
  `PlanningRunResponse` gains `Scope`.
- **Application**: `Services/Teams/` use cases `ListTeams`, `CreateTeam`, `RenameTeam`,
  `DeleteTeam` (clears members' team, then removes), `SetTeamMembers` (replace membership);
  Add/Update team member accept `teamId`. `StartPlanningRun` validates the scope request,
  resolves teams to member IDs, stores the snapshot. `RunPlanningJobHandler` maps the snapshot
  to `PlanningPoolScope` in `StartPlanning`. Plan version, swap and discussion use cases pass the
  run's scope through.
- **Infrastructure**: `teams` table, `team_members.team_id` FK `ON DELETE SET NULL`, unique
  index `(owner_id, name_key)`, owner query filter; `planning_runs.scope` as owned JSON
  (default `EntirePool` for old rows); `EfTeamRepository`; `EfResourcePoolSource` filters by
  the given member IDs.
- **Api**: `Endpoints/ResourcePool/TeamEndpoints.cs`; start endpoint reads an optional body.
- **PlanForge.Agents.Abstractions**: `PlanningPoolScope`, `BlueprintStrategy` (ADR 0059);
  `StartPlanning.Scope`; port parameter `memberIds`; requests gain `Scope`.
- **PlanForge.Agents**: `RunContext.Scope` (nullable = entire pool); `PoolSkillIndexFactory` and
  `CapacityAllocatorExecutor` pass the member selection; `SolutionArchitectStep` offers no pool
  tools and renders the best-fit prompt section for `BestTechnicalFit`; `OriginTagPolicy.Derive`
  takes the strategy. Topology stays 5 (no graph change).
- **src/web**: resource-pool feature: teams in store and API service, `team-list`,
  `team-name-dialog`, `team-members-dialog`, Team column, filter and form select. Projects
  feature: `planning-scope-dialog`, `startRun(projectId, request)`, own `TeamOption` model (a
  feature never imports another feature), scope line. Shared: *Choice group* (new pattern).

Patterns: value objects for invariants; Null-Object-like default `PlanningPoolScope.EntirePool`
so existing callers and old checkpoints keep today's behaviour; snapshot (ADR 0060).

## 3. Contracts

**Library (Abstractions)**
```csharp
public enum BlueprintStrategy { PreferPoolSkills, BestTechnicalFit }
public sealed record PlanningPoolScope(IReadOnlyList<MemberId>? MemberIds, BlueprintStrategy Strategy)
{ public static PlanningPoolScope EntirePool { get; } }
public sealed record StartPlanning(PlanningRunId RunId, ProjectRef Project, int ProjectWeeks,
    int MapParallelism, AllocationPolicy Policy, PlanningPoolScope Scope);
// IResourcePoolSource
Task<PoolSkillSnapshot> GetSkillSnapshotAsync(IReadOnlyList<MemberId>? memberIds, CancellationToken ct);
Task<PoolAvailability> GetAvailabilityAsync(IReadOnlyList<MemberId>? memberIds, CancellationToken ct);
// SwapSuggestionRequest, BlueprintDiscussionRequest: + PlanningPoolScope? Scope = null (null = EntirePool)
```

**DTOs**
- `TeamResponse(Guid Id, string Name, int MemberCount)`; `TeamNameRequest(string Name)`;
  `SetTeamMembersRequest(IReadOnlyList<Guid> MemberIds)`.
- `TeamMemberResponse` + `Guid? TeamId, string? TeamName`; `AddTeamMemberRequest` and
  `UpdateTeamMemberRequest` + `Guid? TeamId`. Member rules response + `int MaxTeamNameLength`.
- `StartPlanningRunRequest(string Mode, IReadOnlyList<Guid>? TeamIds)`; `Mode` is
  `EntirePool | Teams | BestTechnology`.
- `PlanningScopeResponse(string Mode, IReadOnlyList<Guid> TeamIds, IReadOnlyList<string> TeamNames)`
  added as `Scope` to `PlanningRunResponse`, `PlanVersionResponse` and
  `PlanVersionSummaryResponse`. Team IDs and names are the snapshot, in the same order; empty
  unless `Teams`. The names are for display; the scope dialog matches teams by ID.

**Endpoints** (`/api/resource-pool`, owner-scoped; other owners' teams are 404)
| Route | Success | Failures |
|---|---|---|
| `GET /teams` | 200 `TeamResponse[]` by name | - |
| `POST /teams` | 201 `TeamResponse` | 400 `name` (blank, too long, `ResourcePool.DuplicateTeamName`) |
| `PUT /teams/{teamId}` | 200 `TeamResponse` | 400 `name`; 404 |
| `DELETE /teams/{teamId}` | 204 | 404 |
| `PUT /teams/{teamId}/members` | 200 `TeamResponse` | 400 `memberIds` (unknown member); 404 |
| `POST/PUT /members…` (changed) | as today | + 400 `teamId` (`ResourcePool.TeamNotFound`, `ResourcePool.TooManyTeamMembers`) |
| `POST /api/projects/{id}/planning-runs/` (changed, body optional; none = `EntirePool`) | 202 | + 400 `mode`/`teamIds` (`Teams` with none, team given in other modes, unknown team); 422 `Planning.ScopeHasNoMembers` (a picked team has no members) |

`PUT /teams/{id}/members` makes the team's members exactly the list: listed members move here
(leaving any other team), former members not listed get no team.

**Angular models**: `Team { id; name; memberCount }`, `TeamMember` + `teamId: string | null;
teamName: string | null`, `StartPlanningRunRequest { mode: PlanningScopeMode; teamIds: string[] }`,
`PlanningScope { mode: PlanningScopeMode; teamIds: string[]; teamNames: string[] }`,
`type PlanningScopeMode = 'EntirePool' | 'Teams' | 'BestTechnology'`.

## 4. Flow

Team mode run:
1. UI opens the scope dialog, loads `GET /teams`, user picks Payments, Start →
   `POST planning-runs {mode: "Teams", teamIds: [p]}`.
2. `StartPlanningRunHandler` loads teams (owner-filtered), checks each has members, builds
   `PlanningScope` (team names, member IDs as now), creates the run, queues the job; 202.
3. `RunPlanningJobHandler.OpenStartAsync` passes `new PlanningPoolScope(memberIds,
   PreferPoolSkills)`; `PlanningStart` stores it in `RunContext`.
4. Solution Architect, decision and Task Decomposer build `PoolSkillIndex` from
   `GetSkillSnapshotAsync(memberIds)`: tools and `Pool-Aligned` tags see only Payments.
5. `CapacityAllocatorExecutor` calls `GetAvailabilityAsync(memberIds)`: only the 3 members get
   tasks; uncovered tasks are unassigned with a gap reason (existing allocator rule).
6. The proposal's availability is stored with version 1; pins, estimates and What-If reallocate
   from it, so the scope holds for every version (same `RunId`).

Best technology: step 3 passes `(null, BestTechnicalFit)`; step 4 offers no pool tools, renders
the prompt without the pool section, and `OriginTagPolicy` returns `Recommended` where it would
have returned `PoolAligned`; holder counts still mark potential gaps.

Failure: Payments emptied between dialog and Start → step 2 returns 422
`Planning.ScopeHasNoMembers`; no run is created; the dialog shows the API text.

## 5. UX

Spec: [docs/ux/team-planning-scope.md](../ux/team-planning-scope.md) (journey, screen map,
wireframes, states, keyboard, copy, checklist). Summary: Resource pool page gains a Teams panel
(New team, Members, Rename, Delete), a Team column and a Team filter (All teams, each team,
No team); the member form gains a Team select. "Start planning" opens a scope dialog (Entire pool
checked by default, Teams with team checkboxes and member counts, Best technology) whose Start
button stays focusable but disabled with a visible reason until a team is picked. A scope line
shows on the run panel, Blueprint page, Plan tab and versions. New design-system pattern
*Choice group*; no new tokens.

## 6. Tests

- **Domain**: `TeamName` (trim, blank, 60/61 chars, key ignores case); `Team.Rename`;
  `AssignToTeam` moves and clears; `PlanningScope` rejects `Teams` without teams or members and
  teams in other modes.
- **Application**: create/rename duplicate (other case) → 400, nothing saved; same name for two
  owners allowed; delete leaves members with no team; `SetTeamMembers` moves members from
  another team and clears dropped ones; member add/update with unknown `teamId`; start with no
  body = `EntirePool`; `Teams` with none/unknown/empty team; snapshot keeps names after rename
  and delete; job maps every mode to the right `PlanningPoolScope`.
- **Infrastructure** (PostgreSQL): owner filter on teams with two owners; unique index;
  `ON DELETE SET NULL`; `EfResourcePoolSource` filters by IDs and returns all for null; old run
  rows read as `EntirePool`.
- **Api**: each route's status codes and ProblemDetails fields; other owner's team 404.
- **Agents** (fake `IChatClient`): Team scope: snapshot and availability requested with the IDs,
  allocation only to them, uncovered task unassigned; `BestTechnicalFit`: no pool tools offered,
  prompt lacks the pool section, no `PoolAligned` tag even when the pool holds the skill, gaps
  still flagged; `EntirePool`: existing workflow tests pass unchanged (regression, AC B5);
  checkpoint without `Scope` resumes as entire pool.
- **Web** (Vitest): store teams CRUD and team filter incl. No team; team-list, dialogs and form
  select DOM specs; scope dialog default, disabled reason, empty team disabled, emitted request;
  scope line per mode; Choice group component specs.

## 7. Work breakdown

Item A (steps 1-4) is demoable before Item B starts.
1. [developer · add-domain-model] `Team`, `TeamName`, `TeamId`, limit, `TeamMember.TeamId` and
   `AssignToTeam`, errors; tests.
2. [developer · add-persistence] teams table, FK, unique index, owner filter, migration,
   `EfTeamRepository`, member repository additions; database tests with two owners.
3. [developer · add-api-endpoint] team use cases and routes, member `teamId` in add/update and
   response, `maxTeamNameLength`; tests.
4. [developer · add-angular-feature] (+ build-ui-component, add-signal-store) shared Choice
   group, teams in store/API, Teams panel, dialogs, Team column, filter, form select; specs.
   *Demo A.*
5. [developer · add-workflow-checkpoint] (+ add-agent-tool, write-agent-prompt,
   test-agents-with-fake-llm) ADR 0059 library changes: scope records, port parameter,
   `RunContext.Scope`, pool reads, `OriginTagPolicy` strategy, best-fit prompt section, request
   scope; Abstractions README; tests.
6. [developer · add-use-case] (+ add-persistence) `PlanningScope` on the run, migration, start
   body and validation, job mapping, scope in run and version responses, swap/discussion pass
   the scope; tests.
7. [developer · add-angular-feature] scope dialog on the
   Documents tab, `startRun` body, scope line on run panel, Blueprint, Plan tab, versions; specs.
8. [developer · update-codebase-tour] tour, ADR index (0059, 0060), `docs/architecture.md`
   (port signature, scope in the start flow).

## 8. Risks and open questions

- Best technology: without the pool list the model may name a skill differently from the pool
  ("ASP.NET" vs ".NET"); gaps could be overstated. Mitigation: existing normaliser and aliases.
- A What-If that names a member outside the run's scope: the allocator only knows the stored
  availability; step 6 checks the existing unknown-member path rejects it and adds a test.
- Question for the user: should **Teams** mode also let the user include members with no team?
  Assumed no (not in the backlog item).
- Question: is 60 characters the right team name limit? Assumed, configurable later.

## 9. ADRs written

- [docs/adr/0059-planning-pool-scope-in-the-agents-library.md](../adr/0059-planning-pool-scope-in-the-agents-library.md) (Proposed)
- [docs/adr/0060-teams-and-a-run-scope-snapshot.md](../adr/0060-teams-and-a-run-scope-snapshot.md) (Proposed)
