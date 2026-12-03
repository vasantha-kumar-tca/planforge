# Plan: Plan hierarchy (epic → story → task), tree, filters and charts (B, C, D)

Branch `feat/day5-allocator`. Decision record: [ADR 0040](../adr/0040-plan-hierarchy-checked-in-csharp-with-derived-owners-and-rollups.md) (Accepted).
Gate 1 approved on 2026-12-02; the product owner's decisions are in §7. The contracts in §3 are
aligned with [the UX spec](../ux/plan-hierarchy.md) §9 "Data the UI needs"; §3.5 lists where the
names differ. No new project, package or project reference.

## 1. Goal

The Plan tab shows the plan as epics that contain stories that contain tasks. Each story has an
owner and each task has its assignees. Every level shows hours and counts that C# computed. The
user filters the tree by person, layer, status or text, and charts of hours and load follow the
same filters.

- **B1** The decomposer proposes the tree. C# numbers it `E1..`, `S1.1..` (epic, then story
  within it) and `T1..` (plan-wide).
- **B2** An invalid tree (duplicate key, a task in two stories, an orphan, an empty story or
  epic, a dependency cycle, over the limits) gets one repair round with every error listed. If
  it is still invalid, the run is `Failed` with `TasksInvalid` and a clear message, and Retry
  works.
- **B3** Each story has one owner (the rule in §2), or none when none of its tasks is assigned.
- **B4** Roll-ups per story and epic come from C#: hours split into assigned, unassigned and
  skill gap; task, unassigned and skill-gap counts; and people. Each task is exactly one of
  Assigned, Unassigned or Skill gap.
- **B5** An estimate edit gives a new version whose ancestor roll-ups reflect the new hours.
- **B6** Flat plans are not supported. Local databases are reset (§7).
- **C1** The tree expands and collapses, and shows roll-ups and owners.
- **C2** Filters for assignee (task assignees only), layer, status and text. The ancestors of a
  match stay visible as context rows. Roll-ups count matching tasks only; the summary keeps the
  whole-plan totals and adds "Showing n of m tasks".
- **D1** Charts: hours by epic (assigned, unassigned, skill gap); people load against capacity;
  hours by layer and by skill. Every number comes from the API. The People table stays under
  the tree, and the People load chart is in the Charts view (both kept).
- **D2** Each chart has a table alternative.
- **D3** The filters drive the charts.

## 2. Design

**Agents.Abstractions** (`Planning/`): new `PlanEpic` and `PlanStory`. `PlanTask` gains
`StoryId`. New `StoryOwner`. `AllocationResult` gains `StoryOwners`. `PlanProposal` gains
`Epics` and `Stories`.

**Agents**
- `Agents/TaskDecomposer/PlanHierarchyProposal`: replaces `TaskBreakdownProposal`. It is the
  nested LLM record: epics → stories → `ProposedTask` (unchanged).
- `Tasks/PlanHierarchyFlattener`: turns the nested proposal into flat lists of keys with parent
  keys.
- `Tasks/PlanHierarchyValidator`: the tree rules (B2), giving a `PlanHierarchyCheck` with one
  list per rule.
- `Tasks/TaskBreakdownVerifier` → `PlanHierarchyVerifier`: the existing field checks (moved into
  `ProposedTaskChecks` to stay under about 200 lines), then the hierarchy check and the graph
  check. It assigns E/S/T ids depth-first.
- `Tools/ValidateTaskGraphTool` → `ValidatePlanHierarchyTool` (`validate_plan_hierarchy`): the
  flattener, the validator and `TaskGraphValidator`.
- `Allocation/StoryOwnerSelector`: chooses the owner from the story's assignees by most hours in
  the story, then most of its tasks, then the lowest ordinal member id. Owning costs no hours.
  `PlanAllocator` calls it after `CapacityAllocator`. `AllocationRequestValidator` adds the rule
  "every task names a story".
- `Workflow/Messages.TaskBreakdown` gains `Epics` and `Stories`. `PlanningTopology.Version` = 4.
  The JSON contexts register the new types. `Prompts/TaskDecomposer.md` changes (§3.6).

**Domain**: the model does not change. Plan content is the library's data, stored as JSON
(`PlanVersion` remarks). `PlanVersionErrors` adds `UnknownTaskStatus(value)` and
`FilterTextTooLong(max)`, both validation errors.

**Application.Contracts**: `PlanContent` gains `Epics` and `Stories`, filled by `From(proposal)`.

**Application**
- `Models/Plans/PlanTaskStatus` (enum `Assigned | Unassigned | SkillGap`), with
  `Helpers/Plans/TaskStatusClassifier` as the only mapping from an allocation to a status.
- `Models/Plans/PlanFilterRequest` (the four optional query values) and
  `Services/Plans/PlanFilterRequestValidator`, shared by the three handlers below. It turns a
  valid request into `Helpers/Plans/PlanBreakdownFilter` (typed status, trimmed text).
- `Helpers/Plans/PlanTaskMatcher`: a task is in scope when it passes every filter that is set
  (AND). The assignee matches the task's assignees only, not story owners. The text matches,
  ignoring case, the id or title of the task, its story or its epic, so a matching epic or story
  takes in its tasks (subject to the other filters).
- `Helpers/Plans/PlanRollupCalculator`: one roll-up over any set of tasks.
- `Helpers/Plans/PlanBreakdownBuilder`: the tree of in-scope tasks, with roll-ups, people, owners
  and `IsContext` flags. `Helpers/Plans/PlanChartsBuilder`: the four chart series over in-scope
  tasks. `Helpers/Plans/PlanFilterOptionsBuilder`: the whole-plan filter choices.
- `PlanVersionPresenter` takes the version and a `PlanBreakdownFilter`: tasks gain `StoryId`,
  `EpicId` and `Status`; `Totals` gains the whole-plan counts; it adds `Epics`, `Filter`,
  `FilterOptions` and `Charts` (§3.3).
- `GetLatestPlanVersionQuery`, `GetPlanVersionQuery` and `ChangeTaskEstimateCommand` gain
  `PlanFilterRequest Filter`. The three handlers validate it and pass it to the presenter, so the
  `201` of an estimate edit already holds the filtered view of the new version. The edit itself
  does not change: `content with { ... }` keeps the hierarchy, and the allocator recomputes the
  owners.

**Infrastructure**: no schema change and no migration (ADR 0040).

**Api** (`Endpoints/Plans/PlanVersionEndpoints`): no new route. The two GETs and `POST
estimate-changes` bind the filter query parameters (§3.4).

**src/web** (`features/projects`): model, API service, `PlanStore` (filters, version with the
latest answer winning, the current filter sent with every read and estimate edit), `plan-tree`,
`plan-filter-bar`, `plan-charts`. In `shared/ui/`: `rm-stacked-bar-chart` and `rm-load-chart`,
each with a table toggle. `task-table`'s row view and estimate editor are reused in the tree's
task rows, and `task-table` is removed once the tree replaces it. The People table stays under
the tree as built (`members`).

**Filtering in the API, not the browser.** The charts and roll-ups of a filtered view are sums.
Computing them in TypeScript would break "the UI computes no business number" and give a second
definition of each figure. About 60 tasks keep the request cheap. The text filter is debounced
(300 ms) and only the latest answer is applied.

**Chart dependency** (evaluate-dependency). `chart.js` 4.5.1
([releases](https://github.com/chartjs/Chart.js/releases)): **AVOID**. It is MIT-licensed and
actively maintained. But it draws on a canvas with no DOM for screen readers, its colours are set
in JavaScript instead of by our CSS tokens, and it needs a wrapper. Four bar charts are about 100
lines of SVG and CSS, so no package is added.

**Filters on the existing routes, not a separate breakdown route.** The UX spec wants one
response per filter change and a filtered `201` after an estimate edit. With the filter on the
version reads and the edit, one response shape serves all three, and the UI never has to join a
version with a breakdown fetched separately. About 60 tasks keep the full response small.

Patterns: Builder (`PlanBreakdownBuilder`) and Presenter (existing). There is no new interface:
each class is pure and has one consumer.

## 3. Contracts

### 3.1 Agents.Abstractions

```csharp
public sealed record PlanEpic(string EpicId, string Title, string? Description);                 // "E1"
public sealed record PlanStory(string StoryId, string EpicId, string Title, string? Description); // "S1.2"
public sealed record PlanTask(string TaskId, string StoryId, string Title, string Layer, string SkillName,
    string SkillKey, int MinimumProficiency, decimal EstimatedHours, IReadOnlyList<string> DependsOn);
public sealed record StoryOwner(string StoryId, MemberId MemberId, decimal StoryHours);
public sealed record AllocationResult(IReadOnlyList<Assignment> Assignments, IReadOnlyList<UnassignedTask> Unassigned,
    IReadOnlyList<MemberLoad> Loads, IReadOnlyList<StoryOwner> StoryOwners);   // owned stories only, StoryId order
public sealed record PlanProposal(TechBlueprint Blueprint, IReadOnlyList<PlanEpic> Epics, IReadOnlyList<PlanStory> Stories,
    IReadOnlyList<PlanTask> Tasks, AllocationResult Allocation, PoolAvailability Pool, AllocationPolicy Policy, int ProjectWeeks);
```

The limits are constants in `PlanHierarchyVerifier`: 1–12 epics, 1–40 stories, 1–60 tasks,
titles of 200 characters at most, and descriptions of 300 characters at most. A blank
description becomes `null`; the UX panels show the description of an epic or story (UX §9.2).
Ids are the keys the UI shows: `E{n}`, `S{epic}.{n}` and plan-wide `T{n}`.

### 3.2 Application.Contracts

`PlanContent(Blueprint, Epics, Stories, Tasks, Allocation, Pool, Policy, ProjectWeeks)`.

### 3.3 DTOs (Application `Models/Plans/`)

```csharp
PlanFilterRequest(string? Q, Guid? Assignee, string? Layer, string? Status)                  // query values, all optional
PlanTaskResponse(... 5a fields ..., string StoryId, string EpicId, string Status)            // added; whole plan
PlanVersionResponse(... 5a fields incl. Tasks, Members ..., PlanTotalsResponse Totals,
    IReadOnlyList<PlanEpicNodeResponse> Epics, PlanFilterResponse Filter,
    PlanFilterOptionsResponse FilterOptions, PlanChartsResponse Charts)                         // 4 added
PlanTotalsResponse(int EpicCount, int StoryCount, int TaskCount, decimal EstimatedHours, decimal AssignedHours,
    decimal UnassignedHours, decimal SkillGapHours, int UnassignedTaskCount, int SkillGapTaskCount) // whole plan, never filtered
PlanRollupResponse(int TaskCount, decimal EstimatedHours, decimal AssignedHours, decimal UnassignedHours,
    decimal SkillGapHours, int UnassignedTaskCount, int SkillGapTaskCount)                      // matching tasks only
NodePersonResponse(Guid MemberId, string? MemberName, decimal AssignedHours, int OwnedStoryCount)
StoryOwnerResponse(Guid MemberId, string? MemberName, decimal StoryHours)
PlanStoryNodeResponse(string StoryId, string Title, string? Description, bool IsContext, StoryOwnerResponse? Owner,
    PlanRollupResponse Rollup, IReadOnlyList<NodePersonResponse> People, IReadOnlyList<string> TaskIds)
PlanEpicNodeResponse(string EpicId, string Title, string? Description, bool IsContext, PlanRollupResponse Rollup,
    IReadOnlyList<NodePersonResponse> People, IReadOnlyList<PlanStoryNodeResponse> Stories)
HoursSplitRowResponse(string Key, string Label, decimal AssignedHours, decimal UnassignedHours, decimal SkillGapHours, decimal TotalHours)
PersonLoadResponse(Guid MemberId, string? MemberName, decimal AssignedHours, decimal AvailableHours, decimal? UtilisationPercent)
PlanChartsResponse(IReadOnlyList<HoursSplitRowResponse> HoursByEpic, IReadOnlyList<PersonLoadResponse> PeopleLoad,
    IReadOnlyList<HoursSplitRowResponse> HoursByLayer, IReadOnlyList<HoursSplitRowResponse> HoursBySkill)
PlanFilterResponse(string? Q, Guid? Assignee, string? Layer, string? Status, int MatchedTaskCount)   // echo, normalised
MemberOptionResponse(Guid MemberId, string? MemberName)
PlanFilterOptionsResponse(IReadOnlyList<MemberOptionResponse> People, IReadOnlyList<string> Layers) // whole plan
```

Meanings:
- **Status.** Each task is exactly one of `Assigned`, `Unassigned` (no assignee for a capacity or
  pin reason) or `SkillGap` (`NoQualifiedMember`). In every roll-up and total,
  `EstimatedHours = AssignedHours + UnassignedHours + SkillGapHours`, and each count is the count
  of that status. `totals.unassignedHours` and `totals.unassignedTaskCount` no longer include
  skill gaps (a change from 5a).
- **Totals vs roll-ups.** `Totals` always covers the whole plan. `Epics`, every `Rollup`,
  `People` and `Charts` cover the matching tasks only. `Filter.MatchedTaskCount` with
  `Totals.TaskCount` gives "Showing n of m tasks"; with no filter they are equal.
- **Context.** `IsContext` is true when a filter is on and the node's own id or title does not
  match `q` (or there is no `q`): it is shown only because tasks below it match. With no filter
  every node has `IsContext = false`. Nodes with no matching task are left out.
- **People.** On a node: members with assigned hours on its matching tasks, plus the owners of
  its shown stories (who may have 0 matching hours). `OwnedStoryCount` counts the shown stories
  of that node the person owns (0 or 1 on a story). Order: `AssignedHours` highest first, then
  name, then id.
- **Owner.** The story's owner (ADR 0040 rule), shown whatever the filter. `null` means "No
  owner": none of the story's tasks is assigned.
- **TaskIds** are the story's matching tasks in `T` order. They refer to `Tasks`, which is sent
  once for the whole plan; the UI looks each task up there and adds nothing up.
- **Charts.** `HoursByEpic`: `Key` = epic id, `Label` = title, epics in id order. `HoursByLayer`:
  `Key` = `Label` = layer. `HoursBySkill`: `Key` = skill key, `Label` = skill name. Layer and
  skill rows by `TotalHours` highest first, then label. `PeopleLoad`: every pool member, hours
  from matching tasks against full available hours, by `AssignedHours` highest first, then name,
  then id.
- **Filter options** are always for the whole plan: people with any assignment, by name; layers
  in blueprint order. The status choices are fixed in the UI.
- `Members` (5a) is unchanged and still drives the People table under the tree.

### 3.4 Endpoints

No new route. These three take the optional query parameters
`q={text}&assignee={guid}&layer={text}&status={Assigned|Unassigned|SkillGap}` (one value each;
`status` ignores case, so the UX values `unassigned` and `skillGap` work):

| Route | Success |
|---|---|
| `GET /api/projects/{projectId}/plan-versions/latest` | `200 PlanVersionResponse` |
| `GET /api/projects/{projectId}/plan-versions/{versionId}` | `200 PlanVersionResponse` |
| `POST /api/projects/{projectId}/plan-versions/{versionId}/estimate-changes` (body unchanged) | `201 PlanVersionResponse` for the new version, filtered by the same parameters |

| Failure | When |
|---|---|
| `400 ValidationProblem` | `status` is not one of the three values (field `status`). `q` is longer than 100 characters after trimming (field `q`). A malformed `assignee` guid is rejected by binding. The estimate-edit errors of 5a are unchanged. |
| `404 Plans.NoPlanYet`, `404 Plans.VersionNotFound`, `409 Plans.VersionStale` | As in 5a. |

A filter that matches nothing is `200` (or `201`) with empty `Epics`, `MatchedTaskCount = 0`
and zero chart rows. An unknown layer or an assignee who is not in the pool is not an error; it
matches nothing.

### 3.5 Angular (`models/plan.model.ts`) and UX reconciliation

One interface for each DTO above (`PlanTotals` extended, `PlanRollup`, `NodePerson`,
`StoryOwner`, `PlanStoryNode`, `PlanEpicNode`, `HoursSplitRow`, `PersonLoad`, `PlanCharts`,
`PlanFilter`, `MemberOption`, `PlanFilterOptions`), plus `PlanFilterQuery { q?, assignee?,
layer?, status? }` and `type PlanTaskStatus = 'Assigned' | 'Unassigned' | 'SkillGap'`. `PlanTask`
adds `storyId`, `epicId` and `status`. `PlanVersion` adds `epics`, `filter`, `filterOptions` and
`charts`.

Aligned with UX §9: the same query parameters on the two reads and the estimate edit; one
response per filter change; `isContext`; descriptions; owner; totals with epic, story and task
counts; the filter echo with `matchedTaskCount`; whole-plan filter options; the four filtered
chart series; disjoint unassigned and skill-gap figures; the 5a errors. Where names differ (the
meaning is the same):
- no separate `key`: the id is the key ("E1", "S1.2", "T7");
- a story lists `taskIds` into `tasks` instead of nesting task objects;
- `rollup` holds the figures and `people` sits beside it on the node;
- chart rows share one shape (`key`, `label`) for epic, layer and skill;
- `filterOptions.people` uses `MemberOption`.

Not provided: `peopleLoad[].isOverCapacity` (deferred with the over-capacity flag; the UX spec
allows it to be absent), and a fallback for old flat plans (see §7).

### 3.6 Decomposer prompt and tool

- Output: `{ epics: [{ epicKey, title, description, stories: [{ storyKey, title, description,
  tasks: [ProposedTask] }] }] }`. A description is one plain sentence, optional.
- Placeholders: `{{max_epics}}`, `{{max_stories}}` and `{{max_tasks}}`.
- Rules: an epic is one capability area of the digest. A story is a slice of value that can be
  shown on its own and may cross layers. Every story has at least one task, and every task is in
  exactly one story. `taskKey` is unique across the plan, and `dependsOn` may name a task in
  another story. Do not name owners or people.
- Tool: `validate_plan_hierarchy({ epics: [...] })` returns `{ valid, duplicateKeys[],
  tasksInSeveralStories[], emptyStories[], emptyEpics[], unknownDependencies[], cycles[],
  overLimits[] }`. Input it cannot read gives an error result.
- The failure message names no titles: "The Task Decomposer gave no usable epic, story and task
  breakdown."

## 4. Flow

**Main.**
1. The blueprint is approved, and the decomposer calls `list_skill_vocabulary` and then
   `validate_plan_hierarchy`.
2. It answers with the nested tree. `PlanHierarchyVerifier` checks the fields, flattens the tree,
   checks the hierarchy and the dependency graph, and gives ids.
3. `TaskBreakdown(Blueprint, Epics, Stories, Tasks)` goes to `CapacityAllocatorExecutor`.
4. `PlanAllocator` runs: `CapacityAllocator`, then `StoryOwnerSelector`.
5. The `PlanProposal` is saved as version 1.
6. `GET latest` → `PlanFilterRequestValidator` → the presenter → `PlanBreakdownBuilder` and
   `PlanChartsBuilder` with no filter.
7. A filter change → `GET plan-versions/{versionId}?q=..&status=..` → the same path with the
   filter.
8. An estimate edit → `POST estimate-changes?<current filter>` → `ChangeTaskEstimateHandler`
   reallocates, which recomputes the owners → a new version → the presenter answers `201` with
   that version's roll-ups and charts for the same filter.

**Failure (filter).** `GET latest?status=Done` → `400 ValidationProblem` with a `status` field
error; the UI keeps the previous answer.

**Failure.** The answer puts T7 in two stories and leaves S4 empty. The verifier rejects it,
and the repair round sends both errors. The second answer is still invalid, so a
`RunFailureRequest(DecomposingTasks, TasksInvalid, message, TaskInput)` follows. The run is
`Failed`, and Retry re-runs only the decomposer, with a fresh repair round.

## 5. Tests

- **Agents (pure):**
  - The validator: each rule, alone and combined.
  - The flattener and id assignment: depth-first, dependencies rewritten across stories.
  - The verifier: limits at each boundary, and a task in two stories.
  - `StoryOwnerSelector`: a single assignee; a split task; each tie-break; no assignment means no
    owner; the result does not depend on input order; the owner never changes a `MemberLoad`.
  - `PlanAllocator`: assignments are the same with and without grouping.
  - The tool: malformed input, and each kind of finding.
  - `AllocationRequestValidator`: a blank `StoryId`.
- **Agents (fake `IChatClient`):**
  - A valid tree goes through to the `PlanProposal`.
  - An invalid tree, then a repair, then success.
  - An invalid tree twice gives `TasksInvalid`, and Retry succeeds.
  - The prompt has the placeholders filled, and data in delimited blocks.
  - Topology 4: a v3 run cannot be retried.
- **Application:**
  - The classifier (each reason).
  - The calculator: the parts add up; `UnassignedHours` and `SkillGapHours` do not overlap; the
    order of people.
  - The matcher: AND across filters; text on a task, story or epic, ignoring case; an epic match
    takes in its tasks; the assignee matches assignees, not an owner with no task.
  - The builder: ancestors kept, nodes without a match left out, `IsContext` with and without
    `q`, owners shown whatever the filter, people with `OwnedStoryCount`.
  - Charts: rows and order, and load counting only matching tasks.
  - The presenter: totals stay whole-plan under a filter; `MatchedTaskCount`; filter options
    whole-plan; a deleted member's name.
  - The estimate edit: the `201` is filtered; the story's and epic's roll-ups change.
  - The filter validator: an unknown status, `status` ignoring case, `q` too long.
- **Infrastructure (PostgreSQL):** content with epics, stories and descriptions round-trips.
- **Api:** every status code in §3.4 on all three routes, the filter echo, and `totals`.
- **web:**
  - Store: the filter state; the latest answer wins over a slow earlier one; the estimate edit
    sends the current filter and applies the `201` as is; reload on 409 or 404.
  - Tree: expand and collapse with the keyboard (`aria-expanded`), roll-ups, the owner, "no
    owner".
  - Filter bar: debounce, clear all, no matches.
  - Charts: rendering from the input, the table toggle, accessible names, no sums.

## 6. Work breakdown

0. [ux-designer · design-user-flow / create-wireframe] `docs/ux/plan-hierarchy.md`. Done;
   reconciled in §3.5, remaining spec edits in §7.
1. **B1** [ai-agent-engineer · add-agent-tool] §3.1 records, `StoryOwnerSelector` in
   `PlanAllocator`, the validator rule, and the Agents README, with tests. This step is the
   **contract gate**. Demo: the allocator tests show the owners.
2. **B2** [ai-agent-engineer · write-agent-prompt] The nested proposal, flattener, validator,
   verifier, `validate_plan_hierarchy`, the prompt, topology 4 and the JSON contexts, with
   fake-LLM tests. Demo: a real run saves a tree (visible in the API JSON).
3. **B3** [backend-dev · add-use-case] `PlanContent`, the classifier, calculator, matcher,
   breakdown builder and presenter changes, and the Infrastructure round-trip test. Demo: `GET
   latest` returns the tree and roll-ups, and an estimate edit refreshes them. (After 1, in
   parallel with 2.)
4. **B4** [backend-dev · add-api-endpoint] `PlanFilterRequest`, its validator and errors, the
   filter on the queries and the command, `PlanFilterOptionsBuilder`, and the query binding on
   the three routes, with Api tests. Demo: filters from a `.http` file, including a filtered
   estimate edit.
5. **D1** [backend-dev · add-use-case] `PlanChartsBuilder` and `Charts` in `PlanVersionResponse`,
   with tests. (After 4.)
6. **C1** [frontend-dev · add-signal-store] The model, API service and `PlanStore` (filters sent
   on reads and estimate edits, latest answer wins), with tests. (After §3, in parallel with
   2–5, with test data matching §3.)
7. **C2** [frontend-dev · build-ui-component] `plan-tree`, which replaces `task-table` on the
   Plan tab with the estimate edit in task rows, the summary using `PlanTotals` and "Showing n of
   m tasks", and the People table kept below the tree. Demo: the tree.
8. **C3** [frontend-dev · add-angular-feature] `plan-filter-bar` wired to the store. Demo: the
   filters.
9. **D2** [frontend-dev · build-ui-component] `rm-stacked-bar-chart` and `rm-load-chart` in
   `shared/ui`, with table alternatives.
10. **D3** [frontend-dev · add-angular-feature] `plan-charts` in the Charts view, driven by
    `charts`, including People load. Demo: the filters change the charts.
11. [test-engineer · test-agents-with-fake-llm] An end-to-end workflow test from blueprint
    approval through decomposition and allocation to the saved tree, including the failure in
    §4.
12. [docs-sync · update-codebase-tour] Tour entries (`PlanHierarchyVerifier`,
    `StoryOwnerSelector`, `PlanBreakdownBuilder`, `plan-tree`), `docs/architecture.md` (the
    hierarchy and topology 4), and the ADR index line for 0040.

After C2, C3 and D3, ux-designer runs a UX review, and code-reviewer reviews each step.

How the acceptance criteria map to steps:

| Criterion | Steps |
|---|---|
| B1 | 1, 2 |
| B2 | 2, 11 |
| B3 | 1, 3 |
| B4 | 3 |
| B5 | 3 |
| B6 | §7 note in step 12 |
| C1 | 6, 7 |
| C2 | 4, 6, 8 |
| D1 | 5, 9, 10 |
| D2 | 9 |
| D3 | 5, 10 |

## 7. Risks and open questions

**Product owner decisions (Gate 1, 2026-12-02)**
1. **Owner rule.** The person with the most hours in the story, then more of its tasks, then the
   lowest member id. Owning costs no hours. "No owner" when no task in the story is assigned.
2. **Old flat plans.** No migration. Each developer resets their local database once (drop the
   `reqmapper` database, then start the API).
3. **Filtered views.** Roll-ups and charts count matching tasks only. The summary keeps the
   whole-plan totals plus "Showing n of m tasks". The Assignee filter matches task assignees only.
4. **Status.** Each task is exactly one of Assigned, Unassigned or Skill gap; unassigned hours
   and counts no longer include skill gaps.
5. **Both people views stay.** The People table under the tasks, and the People load chart in
   the Charts view.
6. **Order with Day 5b.** B1–B3 are built before 5b's step 2.

**UX spec items this plan does not follow (for ux-designer; the spec is not edited here)**
- §9.6 asks the API to answer `404 Plans.NoPlanYet` for an old flat plan. Decision 2 means no
  flat plan is read, so there is no such path.
- §5.4 says a search match on an epic or story shows its children only if they match too. This
  plan lets such a match take in its tasks, so the roll-ups of a matched node are not empty.
- §6 checklist ("People load replaces the People table; no People table in the Breakdown view")
  contradicts decision 5 and the spec's own Charts section ("does not replace the People table").
- §9.2 and §9.4 names: see §3.5 for the mapping.

**Risks**
- A larger answer means more tokens and more repair rounds. Mitigation: the tool is called
  before answering, and the limits are in the prompt.
- The model may group by layer instead of by capability. Mitigation: a prompt rule, and an
  evaluation scenario in `tests/ReqMapper.Agents.Evaluation`.
- A database that was not reset fails when it reads an old plan (a deserialisation error).
- Runs paused at checkpoint 1 under topology 3 must be started again.

## 8. Impact on Day 5b (named only; [plan](day5b-matcher-suggestions.md) not edited)

- `AllocationRequest` gets `Pins` on top of task `StoryId`. Pins change the owners, and 5b's
  checker diff could show owner changes (optional).
- `PlanContent` has both `Pins` and `Epics`/`Stories`. `NextPlanVersionWriter` keeps them
  through `with`.
- 5b's `PlanTaskResponse` additions merge with `storyId`, `epicId` and `status`. The pin reasons
  map to `Unassigned`.
- "Topology stays 3" becomes 4. 5b's risk "5a content without `Pins`" goes away with the
  database reset.
- The pin control and commentary move from `task-table` to the tree's task rows and the details
  panel. Its UX addendum (`planning-run.md` §5.8) must match `plan-hierarchy.md`.
- The matcher prompt may get story context. Its verifier does not change.

## 9. ADRs written

- [ADR 0040](../adr/0040-plan-hierarchy-checked-in-csharp-with-derived-owners-and-rollups.md)
  (Accepted, 2026-12-02). docs-sync adds the index line in step 12. This plan does not edit
  `docs/adr/README.md`.
