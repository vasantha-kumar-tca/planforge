# 0041. A lean agent team that loads skills on demand

- **Status**: Accepted
- **Date**: 2026-12-07
- **Supersedes in part**: [ADR 0007](0007-claude-code-workspace.md), its "scrum team of agents"
  and "skills belong to agents" parts: the ten-agent team, the no-edit main session, `skills:`
  preloading and `context: fork`. Its rules and hooks parts still stand.
- **Supersedes in part**: [ADR 0009](0009-ux-designer-role.md), the separate `ux-designer` agent.
  A UX design before UI work is built still stands; the `architect` writes it.
- **Supersedes in part**: [ADR 0022](0022-token-budget-workflow-for-the-agent-team.md), part 4
  (the "agent plus preloaded skills" budget becomes "no preloading", and SKILL.md bodies drop to
  4 KB) and part 6 (`docs-sync` and its `effort: low` are gone). Part 5 (`devex-engineer`) stands.
- **Supersedes in part**: [ADR 0025](0025-agents-report-their-own-checks-instead-of-gate-hooks.md),
  the role names only: the `lead` does what the scrum-master did there (review preconditions,
  Sonnet override on `Re-check:`, the re-check cap). No gate hooks come back.

## Context

The Claude workspace ran ten agents. Every spawn loaded the agent file plus every skill in its
`skills:` list, whether the task needed them or not, and each specialist skill also ran in a
forked context. A typical feature passed through seven agents in sequence (architect, UX
designer, two or three devs, test engineer, reviewer, docs sync), and each one re-read the same
plan and code. Small fixes still needed a dev, a test-engineer pass and a full review.

Anthropic's guidance is that preloaded skills cost tokens on every spawn, that Sonnet handles
most implementation work, that `CLAUDE.md` should stay well under 200 lines, and that rule files
over about 200 lines are followed less reliably. Two rule files had grown large:
`agent-framework.md` (12 KB, 193 lines) and `architecture.md` (9 KB, path-scoped to all of
`src/**`).

## Decision

Evidence from usage logs: 34 sessions, 540 agent runs, about $466 at list prices. The main session
on Opus with 1M context cost 27% (average context 127K; one session grew to 754K). The Opus agents
cost 34%; the architect ran 93 times because every plan revision started a fresh Opus run.
Starting agents from scratch (setup plus re-reading files) is about 40% of agent cost. The Sonnet
developers are good value. Quality gates are unchanged.

**Team.** Five agents replace the ten:

| Agent | Model | Replaces |
|---|---|---|
| `lead` (main session) | Sonnet | `scrum-master`; may also make trivial edits (at most 2 files, no logic) |
| `architect` | Opus, effort medium | `solution-architect` and `ux-designer` (plans with a UX section, ADRs, `docs/ux/`, previews; keeps the preview-shots Bash guard) |
| `developer` | Sonnet | `backend-dev`, `ai-agent-engineer`, `frontend-dev`, `test-engineer` and `docs-sync` for its own changes; owns `src/**`, `tests/**`, `compose.yaml`, `docker/**` and nav docs |
| `reviewer` | Opus, effort medium; Sonnet for single-layer `Review:`, Sonnet, low for `Re-check:` | `code-reviewer`, plus the UX review when visual files changed and the test-coverage-gap check |
| `devex-engineer` | Sonnet | unchanged |

- **Main session on Sonnet**: `"model": "sonnet"` in `settings.json` (no `[1m]`) and `model: sonnet`
  in `lead.md`. The hard thinking stays with the Opus `architect` and `reviewer`. Reason: the
  largest single cost line was the Opus lead.
- **No 1M context**: the lead advises `/clear` or a new session after each backlog item.
  `autoCompactWindow` stays 180000. Reason: context was re-billed on every turn; 754K sessions.
- **Effort medium for architect and reviewer.** Architect revisions that only fix review findings
  or make small scope changes run `model: "sonnet"`; a new plan or cross-layer redesign stays on
  Opus. A full `Review:` of a cross-layer change (backend + frontend, or `src/Agents` and
  `src/App`) stays on Opus; a single-layer change runs Sonnet.
- **Plan cap**: the lead checks the plan is at most 15 KB before gate 1 and sends it back once if
  larger. One revision round after gate-1 feedback; beyond that the user decides. Reason: long
  plans are re-read by every later agent.
- **One `developer` agent** replaces separate backend and frontend developers: its skill table is
  the union, loaded on demand, and path-scoped rules still load per file. Reason: fewer agent
  types and runs per feature.
- **Fewer runs**: one developer brief per feature, covering all layers (code, tests and nav
  docs). No separate test, docs or UX pass (UX is in the plan and in `Review:`). The lead batches
  all findings into one send-back per developer. Reason: each fresh run re-reads the same files.

**Skills on demand.** No agent has a `skills:` key, and no skill has `context: fork` or
`agent:`. Each agent body has a `## Skills` table (skill, when to load it) under the line "Load
a skill only when the task matches; never preload.", and each agent has the `Skill` tool. Skill
descriptions are one sentence starting "Use when". Long detail moves to `reference/` files.
`definition-of-done` merges into `review-checklist`; `update-adr-index` merges into
`update-codebase-tour`, which the developer loads. The CLAUDE.md team table names one owner per
skill.

**Workflow by size** (`feature-workflow`):

- Trivial: the lead edits it.
- Workflow change (`.claude/**`, CLAUDE.md workflow parts): `devex-engineer`, then `Review:`
  (Sonnet unless cross-cutting).
- Small fix: one developer brief (it ships tests), then a light reviewer pass on Sonnet, low.
- One-layer feature: developer, then a `Review:` on Sonnet. The architect joins only if a contract changes.
- Cross-layer or UI feature: architect plan with UX section, gate 1, one developer brief per
  feature covering all layers, one `Review:`, at most two `Re-check:`, sprint review at gate 2.

There is no separate test or docs step. Reports (Outcome/Files/Checks/Open issues), both gates,
Conventional Commits, commit-only-when-asked and the re-check cap are unchanged.

**Rules.** `agent-framework.md` is split into `agents-library.md`, `agents-contracts.md`,
`agents-workflow.md`, `external-tools.md` and `llm-endpoints.md`, and the "what goes where"
section of `architecture.md` moves to `app-layers.md`. Each has narrower `paths:`; no rule was
dropped. `architecture.md` keeps the layer table, package placement and cross-cutting rules.

**Historical names.** Older ADRs, plans and `docs/ux/` text use the old agent names; read them as:

| Old name | Now |
|---|---|
| `scrum-master` | `lead` |
| `solution-architect`, `ux-designer` | `architect` |
| `backend-dev`, `frontend-dev`, `ai-agent-engineer`, `test-engineer`, `docs-sync`, `dotnet-dev`, `web-dev` | `developer` |
| `code-reviewer` | `reviewer` |

## Alternatives considered

- **Keep ten agents and only slim the preloaded skills** (ADR 0022's choice). Most of the
  remaining cost was the hand-offs between agents and preloaded recipes the task never used.
- **Separate `dotnet-dev` and `web-dev`.** Chosen first, then reversed: path-scoped
  rules still load per file, so one agent costs nothing extra, and one definition removes a spawn type.
- **Make the main session do all small work.** Anything with logic is better reviewed when a
  developer does it.

## Consequences

- Positive: fewer spawns per feature, no skill text loaded unless used, smaller rule loads for
  most files, and small fixes no longer pay for a test pass and a full Opus review.
- Negative: on-demand loading depends on the agent choosing to load a skill; the skill tables
  and the "load the X skill" line in each brief mitigate this. The developer now owns their tests and nav
  docs, so the reviewer's coverage-gap check carries the weight the test engineer had.
- Enforcement: `.claude/hooks/tests/workspace-budget.test.mjs` checks no `skills:`/`context`/
  `agent:` keys, the skill tables against the CLAUDE.md team table, one owner per skill, models
  and effort, agent files at most 5 KB, SKILL.md at most 4 KB, rules under 200 lines, and the
  `lead` main session.
