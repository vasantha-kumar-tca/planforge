# UX spec: Teams in the resource pool, and the planning scope

- **Status**: Draft
- **Plan**: [Teams in the Resource Pool, and a planning scope](../plans/team-planning-scope.md);
  contract in the plan's §3
- **Module**: Resource Pool Manager (teams); Guided Planning Wizard (scope)

## 1. Users and jobs

- User role: delivery manager, as in [Resource pool §1](resource-pool.md) (the backlog item names
  no other role).
- "When my pool has several teams, I want to group members by team, so I can see and filter who
  belongs where."
- "When a project is for one team, I want to plan with only that team's people, so the plan
  shows what that team can deliver and where it needs help."
- "When I want the best technical answer regardless of who we have, I want to plan without the
  team's skills steering the technology, so I see the gaps honestly."

## 2. Journey

```mermaid
flowchart LR
    Pool["Resource pool page"] --> NewTeam["New team dialog"]
    NewTeam --> Pool
    Pool --> Manage["Team members dialog"]
    Manage --> Pool
    Pool --> MemberForm["Add or edit member: Team select"]
    MemberForm --> Pool
    Docs["Project, Documents tab"] -- "Start planning" --> Scope["Planning scope dialog"]
    Scope -- "Start" --> Run["Run panel (scope line)"]
    Scope -- "Cancel" --> Docs
    Run --> C1{{"Checkpoint 1: blueprint"}}
    C1 --> Plan["Plan tab: summary shows scope"]
    Plan -- "What-If, pins, estimates" --> Plan
```

The scope is fixed for the run. Changing it means **Start planning again**, never What-If.
Checkpoint 1 and 2 are unchanged; the blueprint page shows the scope line so the reviewer knows
why no choice is *Pool-Aligned* in best-technology mode.

## 3. Screen map

| Screen | Route | Page component | Purpose |
|---|---|---|---|
| Resource pool (changed) | `/resource-pool` | `resource-pool-page` | Teams panel; Team column and filter |
| New team / Rename team (dialog) | same | `team-name-dialog` | name a team |
| Team members (dialog) | same | `team-members-dialog` | choose the team's members |
| Member form (changed dialog) | same | `team-member-form` | Team select |
| Planning scope (dialog) | project Documents tab | `planning-scope-dialog` | choose mode and teams, start |
| Run panel, Blueprint, Plan tab, Versions (changed) | existing | existing | show the run's scope |

## 4. Errors and recovery

| Situation | What the user sees | What they can do |
|---|---|---|
| Teams `GET` fails | Teams panel error state "Could not load teams." | Try again |
| Create/rename `400` (`name`: blank, too long, duplicate) | Field error, API text verbatim; dialog stays open | Change the name |
| Rename/delete/members `404` (team gone) | Inline alert in the dialog "This team no longer exists."; list reloads | Close |
| Member save `400` `teamId` (team gone) | Field error on Team select, API text | Pick another team or No team |
| Delete team fails (5xx) | Error in the confirm dialog | Try again or Cancel |
| Scope dialog: teams load fails | Inline alert in the Teams group "Could not load teams." + Try again; Entire pool and Best technology still work | Retry or pick another mode |
| Start `400` (`teamIds`) or `422` `Planning.ScopeHasNoMembers` | Error summary in the scope dialog, API text; focus on it | Change teams |
| Start `422` no ready documents | As today ([planning-run §4](planning-run.md)), dialog closes first | Upload a document |
| Start network or 5xx | Error in the dialog "Could not start planning. Try again." | Start again |

## 5. Screens

### 5.1 Resource pool page, Teams panel (`/resource-pool`, `pages/resource-pool-page/`)

```
+--------------------------------------------------------------------+
| Resource pool                         [New team] [Add member]      |
+--------------------------------------------------------------------+
| Teams (3)                                                          |
| Name            Members                                            |
| Mobile          2                          [Members] [...]         |
| Payments        3                          [Members] [...]         |
| Platform        0                          [Members] [...]         |
+--------------------------------------------------------------------+
| Members (12)               Team: [All teams          v]            |
| Name        Team        Weekly capacity   Skills                   |
| Asha Rao    Payments    40                C# 5  SQL 4      [...]   |
| Ben Ito     No team     32                Angular 3        [...]   |
+--------------------------------------------------------------------+
```

**Regions**: page header with actions; Teams panel (Data table pattern, ordered by name);
Members panel with the Team filter above the existing table or cards.

**Components**
| Component | Kind | Inputs | Outputs |
|---|---|---|---|
| `resource-pool-page` | page (smart) | store: `teams`, `filteredMembers`, `teamFilter` | opens dialogs |
| `team-list` | presentational, `features/resource-pool/components/` | teams (`TeamResponse[]`: `name`, `memberCount`) | `manageMembers`, `rename`, `delete` (team id) |
| `team-member-list` (changed) | presentational | members gain `teamName` (`TeamMemberResponse.teamName`, null shows "No team") | unchanged |
| `rm-select-field` (shared) | Team filter | options "All teams", each `TeamResponse.name`, "No team" | `teamFilterChanged` |

**States**
| State | When | What is shown |
|---|---|---|
| Loading | teams request | Teams panel skeleton rows, label "Loading teams" |
| Empty | no teams | "No teams yet. Group members into teams to plan for one team." + **New team**; filter select hidden |
| Error | teams `GET` fails | Error state "Could not load teams." + Try again; members still load |
| Populated | teams | table as drawn |
| Filter has no rows | filter matches no member | "No members in {team}." in the Members panel, button "Show all teams" |

**Interactions**: New team → `team-name-dialog`; Members → `team-members-dialog`; row overflow
menu: Rename (→ `team-name-dialog`), Delete (→ confirm). Filter → store `filterByTeam(id |
'none' | null)`; client-side over loaded members.

**Keyboard and focus**: header actions → Teams rows (Members, overflow) → filter → member rows.
After create, rename or members save: focus returns to the trigger; on create, to the new row's
Members button. After delete: focus to the Teams panel heading (`tabindex="-1"`). The page's
`role="status"` region announces "Team Payments created.", "Filtered: 3 members.".

**Responsive**: below 600 px both panels use the Record list (cards); the filter sits on its own
row; header actions wrap.

**Copy**: panel heading "Teams"; column "Members"; row button "Members" with hidden ", Payments";
overflow "Rename", "Delete"; toast "Team Payments created." / "Team renamed to Mobile." / "Team
Payments deleted. Its 3 members now have no team.". Confirm: title "Delete Payments?", body
"Its 3 members stay in the pool with no team. Plans already made keep this team's name.",
buttons Cancel / Delete team.

### 5.2 Team name dialog (New team, Rename team)

```
+--------------------------------------------+
| New team                                   |
| Name                                       |
| [Payments                               ]  |
| Up to 60 characters, unique.               |
|                          [Cancel] [Create] |
+--------------------------------------------+
```

One text field. Hint uses `maxTeamNameLength` from `GET /member-rules`. Primary "Create team" /
"Save name"; busy "Saving…". Focus on the field on open. Errors from the API verbatim under the
label; nothing saved. Escape or Cancel closes, focus back to the trigger.

### 5.3 Team members dialog

```
+------------------------------------------------------+
| Members of Payments                                  |
| Checked members are in this team. A member can be in |
| one team only; checking moves them here.             |
| [x] Asha Rao                                         |
| [x] Carl Diaz                                        |
| [ ] Ben Ito          No team                         |
| [ ] Dana Kim         In Mobile                       |
|                               [Cancel] [Save members]|
+------------------------------------------------------+
```

**Components**: `team-members-dialog` (presentational) takes `teamName`, members
(`TeamMemberResponse`: `id`, `name`, `teamId`, `teamName`); emits `save` (member ids). Uses the
new *Choice group* pattern (checkbox kind) in a `fieldset` with legend "Members of Payments".
Each member's current team is visible text ("In Mobile"), so a move is never a surprise.
Empty pool: "No members yet. Add members first." with no Save. Save →
`PUT /teams/{id}/members`; toast "Payments now has 3 members."; focus back to Members button.

### 5.4 Member form (changed)

Adds a Team select after Name: options "No team" (default) and each team by name. Value from
`teamId`. Hint "A member can be in one team." No other change to [Resource pool §5](resource-pool.md).

### 5.5 Planning scope dialog (Documents tab, `planning-scope-dialog`)

```
+------------------------------------------------------------+
| Plan with                                                   |
| Choose who this plan is for. You cannot change it during    |
| the run; start again to use another scope.                  |
| ( ) Entire pool                                             |
|     Every member. Technology follows the team's skills.     |
| ( ) Teams                                                   |
|     Only members of the teams you pick.                     |
|       [x] Payments   3 members                              |
|       [ ] Mobile     2 members                              |
|       [ ] Platform   No members (disabled)                  |
| ( ) Best technology                                         |
|     Pick the best technology, ignoring the team's skills.   |
|     Tasks still go to the entire pool; gaps show who to     |
|     hire or upskill.                                        |
|                                                             |
| Pick at least one team to start.     (shown when blocking)  |
|                                  [Cancel] [Start planning]  |
+------------------------------------------------------------+
```

**Components**: `planning-scope-dialog` (presentational, `features/projects/components/`): inputs
`teams` (`TeamOption[]`: `id`, `name`, `memberCount`), `teamsState` (loading, error, ready),
`busy`, `error`; outputs `start` (`StartPlanningRunRequest`), `cancel`, `retryTeams`. Uses the
*Choice group* pattern (radios, with a nested checkbox list under Teams). The Teams
sub-list is shown only while Teams is selected and sits directly under that radio. The
**Entire pool** radio is checked when the dialog opens.

**States**: teams loading: "Loading teams…" under the Teams radio; no teams: Teams radio
disabled with visible hint "No teams yet. Create teams on the Resource pool page." (link); team
with 0 members: checkbox disabled, visible "No members"; teams error: inline alert + Try again.

**Disabled start**: Start planning uses `aria-disabled` (stays focusable) with the reason
"Pick at least one team to start." as visible text tied by `aria-describedby`.

**Keyboard and focus**: focus on the checked radio on open; Arrow keys move between radios
(native group); Tab → team checkboxes (when Teams) → Cancel → Start planning. On `202` the
dialog closes and focus moves to the run panel heading (as today). On error, focus moves to the
error summary.

**Responsive**: full screen below 600 px (Dialog pattern); size `md`.

### 5.6 Scope line (run panel, Blueprint page, Plan tab summary, Versions list)

A *Summary line* item "Scope: Entire pool" / "Scope: Teams: Payments, Mobile" / "Scope: Best
technology" from `scope.mode` and `scope.teamNames` (names as at run time). Text only; no
colour meaning. On the Blueprint page in best-technology mode a one-line note: "Technology was
chosen without the team's skills, so no choice is Pool-Aligned."

## 6. Acceptance checklist

- [ ] Resource pool: Teams panel renders loading, empty, error and populated with the copy above.
- [ ] Resource pool: Team column shows "No team" for `teamName` null; filter offers All teams,
      each team and No team; the "no rows" state has "Show all teams".
- [ ] Team dialogs: API errors verbatim on the field; focus returns as specified; toasts as copied.
- [ ] Team members dialog: each unchecked member shows their current team as text.
- [ ] Scope dialog: Entire pool checked on open; Start disabled with a visible, described reason
      until a team is picked in Teams mode; empty teams cannot be picked.
- [ ] Scope dialog: radios and checkboxes are native, in `fieldset`/`legend`, targets at least
      24 px, labels clickable, keyboard-only start works.
- [ ] Scope line shows on run panel, Blueprint, Plan tab and each version, from `scope` fields.
- [ ] Below 600 px the panels use cards and the dialogs are full screen.

## 7. Open questions

- None blocking. Assumed: delivery manager role (as resource pool).
