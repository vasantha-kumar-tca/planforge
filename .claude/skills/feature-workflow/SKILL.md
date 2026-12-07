---
name: feature-workflow
description: "Use when work is more than a trivial edit: sizes it into a tier and runs briefs, gates and the review loop."
---

# Feature workflow (lead)

Every brief stands alone (subagents do not see the conversation): goal, acceptance criteria,
contracts, relevant files, prior results, the skill to load, what to report.

**Fewer runs**: one brief per developer per feature, covering code + tests + nav docs. No
separate test, docs or UX pass: UX is part of the architect's plan and UX review is part of the
reviewer's `Review:`. Batch all findings into one send-back per developer.

## 1. Prepare

- `git status`: the working tree must be clean; if not, ask the user how to proceed.
- `git switch -c <type>/<short-name>` (`.claude/rules/git.md`).
- A refined backlog item with agreed acceptance criteria exists (`refine-backlog-item`).

## 2. Size it

| Tier | Test | Flow |
|---|---|---|
| Workflow (`.claude/**`, CLAUDE.md workflow parts) | no product code | `devex-engineer` brief → `Review:` (sonnet; opus if cross-cutting) → ≤2 `Re-check:` → gate 2. |
| Trivial | ≤2 files, no logic (typo, config value, doc line, one-line fix) | You edit it; no review. |
| Small fix | no contract change, no new file a newcomer should find | One developer brief → `Re-check:`-style pass (sonnet, low) on the diff → gate 2. |
| One-layer feature | one layer (backend or frontend), no contract change | Developer brief → `Review:` (sonnet) → ≤2 `Re-check:` → gate 2. |
| Cross-layer or UI feature | backend + frontend, any UI flow/layout change, a contract (DTO, route, port) change, or a new package/project | §3 plan → gate 1 → §4 build → §5 review → gate 2. |

A one-layer change that alters a contract moves up a tier: the architect revises or writes the
plan first. Unsure between tiers: pick the higher one.

## 3. Plan → `architect` (cross-layer/UI)

- Brief: backlog item, blueprint section, constraints. Ask it to load `design-feature-plan`
  (the plan includes the UX section for UI work), plus `evaluate-dependency` for a new package
  and `write-adr` for significant decisions.
- **Model**: a new plan or a cross-layer redesign runs on Opus (agent default). A revision that
  only fixes review findings or makes a small scope change goes to the same agent with
  `model: "sonnet"`.
- Check: every acceptance criterion is covered; each step names `developer`. The plan must be
  ≤15 KB (`wc -c`); if larger, send it back once to be trimmed.
- **Gate 1**: show the user the plan summary (design, contracts, work breakdown, UX flow and
  wireframes, ADRs, open questions). No coding before approval. Allow ONE revision round after
  gate-1 feedback; beyond that the user decides.

## 4. Build → `developer`

- One brief per developer, covering all its plan steps ("do §7 steps 1-4"), by section number,
  not pasted text. Backend and frontend briefs run in parallel once the contract (plan §3) is
  agreed.
- Read each report and `git diff --stat` only. Red `Checks:` go straight back. Assumptions or
  conflicts go to the architect ("revise §N") or the user before continuing.
- No checkpoint or WIP commits.

## 5. Review → `reviewer`

Follow [reference/review-loop.md](reference/review-loop.md): one `Review:`, at most 2
`Re-check:`, then the user decides.

## 6. Close

- Checks green, last reviewer verdict APPROVE.
- **Gate 2**: `sprint-review`. Propose a Conventional Commit message; commit only when the user
  says so.

## Sessions

After a usage-limit stop: `git status`, `git diff --stat`, then re-brief the interrupted step.
After each backlog item advise `/clear` or a new session, not `--resume`/`--continue`.
