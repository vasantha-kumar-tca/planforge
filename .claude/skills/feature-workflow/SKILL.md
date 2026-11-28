---
name: feature-workflow
description: Scrum-master end-to-end delivery flow for a feature or any multi-file change - design, UX spec, approval, build, tests, review loop, docs, sprint review, commit proposal. Every step is delegated.
---

# Feature workflow (scrum-master)

You orchestrate; specialists do every piece of work. You never write code, tests or docs.
Every brief must stand alone (subagents do not see the conversation): goal, acceptance
criteria, contracts, relevant files, prior results, the skill to use, what to report.

## 1. Prepare

- `git status`: the working tree must be clean; if not, ask the user how to proceed.
- `git switch -c feat/<short-name>`.
- Make sure a refined backlog item exists (`refine-backlog-item`), with acceptance criteria the
  user agreed to.

## 2. Design → `solution-architect`

- Brief: the backlog item, the blueprint section, constraints. Ask it to use
  `design-feature-plan`, plus `evaluate-dependency` for any new package and `write-adr` for
  significant decisions.
- Check the plan: every acceptance criterion is covered; each work item names its owner.

## 2b. UX design → `ux-designer` (features with UI only; skip for backend-only work)

- Brief: the backlog item, the plan with its contracts, the blueprint module. Ask for
  `design-user-flow`, then `create-wireframe`, plus `define-design-system` for new tokens or
  patterns. Output: `docs/ux/<feature>.md`.
- Contract gaps it reports go back to the solution-architect; update the plan, then the spec.

## 2c. Gate 1 → user (all work)

- **Show the user the plan summary** (design, contracts, work breakdown, ADRs, open
  questions) and, for UI work, the UX spec (screen map, wireframes, states). Wait for approval.
  No coding before approval.

## 3. Build → dev subagents

Follow the plan's work breakdown in order. Brief with plan section numbers ("do §4 step 2"), not
pasted text. Plans stay <= 15 KB: to change one, ask the architect to "revise §N".

| Work | Owner | Typical skills |
|---|---|---|
| Domain model | `backend-dev` | add-domain-model |
| EF Core persistence | `backend-dev` | add-persistence |
| Use cases | `backend-dev` | add-use-case |
| HTTP endpoints | `backend-dev` | add-api-endpoint |
| Agents, tools, prompts, workflow, LLM provider | `ai-agent-engineer` | add-maf-agent, add-agent-tool, write-agent-prompt, add-workflow-checkpoint, configure-llm-provider, author-maf-skill |
| Angular (brief links the UX spec in `docs/ux/`) | `frontend-dev` | add-angular-feature, build-ui-component, add-signal-store, consume-agent-stream |
| UX questions during the build | `ux-designer` | create-wireframe, define-design-system |

Independent steps against an agreed contract (e.g. backend and frontend) may run in parallel.
Dev agents fix their own red checks before returning; a report with red checks goes straight
back. After each step: read the report and `git diff --stat` only. Do not re-read files the
report covers. Resolve conflicts or assumptions with the architect or the user before continuing.
No checkpoint or WIP commits: commit once, at the end, when the user says so.

## 4. Test → `test-engineer`

Run it after the last build step (the review gate requires it when a plan exists). Brief: the
plan's test section, the acceptance criteria, the changed files, and for UI work the UX spec's
acceptance checklist. Production bugs it reports go to the owning dev agent; then re-run it
after that fix.

Small fix (no plan) whose dev agent shipped tests for it: skip test-engineer.

## 5. Review loop → `code-reviewer` (feature complete: all build steps done, none BLOCKED)

Hooks enforce the brief shape; a wrong one is denied.

1. Brief starts `Review:` (full review, Opus), then: backlog item, plan, branch; ask for
   `review-checklist`, `security-review`, `definition-of-done`. Denied until the build is
   complete, the last build is not BLOCKED, test-engineer ran after the last build (plan exists;
   exempt only when every build step since the last `Review:` is devex-engineer's) and checks
   are green; fix what it names and retry. `Re-check:` needs a prior `Review:` on the branch.
2. **Must fix**: send each to its owner. **Should fix**: fix unless there is a reason not to;
   record skipped ones for the user.
3. Brief starts `Re-check:` with a `Findings to re-check:` section listing the findings
   (file:line). Runs on Sonnet at low effort, covers only those findings, one verdict each. No
   definition-of-done re-check. Repeat from step 2 until APPROVE.
4. Cap: after 2 re-checks, or for a 2nd `Review:`, a permission prompt appears. Stop looping:
   show the user the open findings and let them decide.
5. **UI features**: also run `ux-designer` with a `UX review:` brief (spec, changed `src/web`
   files), in parallel with `Review:`. Must-fix UX findings go to `frontend-dev`; then
   `UX re-check:` with a `Findings to re-check:` section. Same cap. Spec changes it proposes go
   to `ux-designer` afterwards.

## 6. Document → doc owners

Each human doc is written once, in full, by its owner: ADRs and plans by `solution-architect`,
UX specs by `ux-designer`, navigation docs by `docs-sync`. No "terse draft, then expand" step.
Brief `docs-sync` with added/moved/removed files, new ADRs and new UX specs; it runs
`update-codebase-tour` and `update-adr-index`.

## 7. Close

- Confirm checks are green (no blocking message), the reviewer approved (the last `Re-check:` or
  `Review:` verdict is APPROVE), and, for UI work, the UX verdict is APPROVE.
- **Gate 2: `sprint-review`** for the user: what was delivered, how to see it, review outcome,
  skipped findings, follow-ups.
- Propose a Conventional Commit message. Commit only when the user says so.

## Sessions

- The SessionStart digest is the resume point: trust it, do not re-explore. A run it lists as
  INTERRUPTED (e.g. usage limit) is re-briefed first, naming the files changed since it started.
- After a usage-limit stop and between features, advise the user to `/clear` or start a new
  session rather than `--resume`/`--continue`.
