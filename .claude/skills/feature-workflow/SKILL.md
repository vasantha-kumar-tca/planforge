---
name: feature-workflow
description: The scrum-master's end-to-end delivery flow for a ReqMapper feature or any change spanning more than one file - branch, design by solution-architect, UX spec by ux-designer for UI work, user approval, build by the owning dev subagents, tests by test-engineer, review and definition of done by code-reviewer plus ux-review for UI work, docs by docs-sync, sprint review and commit proposal. Owned by the scrum-master; every step is delegated.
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

Follow the plan's work breakdown in order:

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
After each step: read the report and `git diff --stat`. Resolve conflicts or assumptions with
the architect or the user before continuing.

## 4. Test → `test-engineer`

Brief: the plan's test section, the acceptance criteria, the changed files, and for UI work the
UX spec's acceptance checklist. Production bugs it reports go back to the owning dev agent;
then re-run the test-engineer on those areas.

## 5. Review → `code-reviewer` (when the feature is complete)

- Brief: the backlog item, the plan, the branch. Ask for `review-checklist`, `security-review`
  and `definition-of-done`.
- **Must fix**: send each to its owner, then ask the reviewer to re-check those findings only.
  Repeat until APPROVE.
- **Should fix**: fix unless there is a reason not to; record skipped ones for the user.
- **UI features**: run `code-reviewer` and `ux-designer` with `ux-review` (the spec, the
  changed `src/web` files) in parallel. Must-fix UX findings go to `frontend-dev`; ask for a
  re-check of those findings only. Repeat until APPROVE. Once `ux-review` is APPROVE, ask
  `code-reviewer` to re-check the definition of done only, with the UX verdict in the brief.
  Proposed spec changes go to `ux-designer` afterwards.

## 6. Document → `docs-sync`

Brief: added/moved/removed files, new ADRs and new UX specs. Ask for `update-codebase-tour` and
`update-adr-index`.

## 7. Close

- Confirm the Stop-hook checks are green (no blocking message), the reviewer approved with
  the definition of done passing, and, for UI work, `ux-review` approved.
- **Gate 2: `sprint-review`** for the user: what was delivered, how to see it, review outcome,
  skipped findings, follow-ups.
- Propose a Conventional Commit message. Commit only when the user says so.
