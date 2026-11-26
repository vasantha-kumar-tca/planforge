---
name: feature-workflow
description: The scrum-master's end-to-end delivery flow for a ReqMapper feature or any change spanning more than one file - branch, design by solution-architect, user approval, build by the owning dev subagents, tests by test-engineer, review and definition of done by code-reviewer, docs by docs-sync, sprint review and commit proposal. Owned by the scrum-master; every step is delegated.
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
- **Gate 1: show the user the plan summary** (design, contracts, work breakdown, ADRs, open
  questions) and wait for approval. No coding before approval.

## 3. Build → dev subagents

Follow the plan's work breakdown in order:

| Work | Owner | Typical skills |
|---|---|---|
| Domain model | `backend-dev` | add-domain-model |
| EF Core persistence | `backend-dev` | add-persistence |
| Use cases | `backend-dev` | add-use-case |
| HTTP endpoints | `backend-dev` | add-api-endpoint |
| Agents, tools, prompts, workflow, LLM provider | `ai-agent-engineer` | add-maf-agent, add-agent-tool, write-agent-prompt, add-workflow-checkpoint, configure-llm-provider, author-maf-skill |
| Angular | `frontend-dev` | add-angular-feature, build-ui-component, add-signal-store, consume-agent-stream |

Independent steps against an agreed contract (e.g. backend and frontend) may run in parallel.
After each step: read the report and `git diff --stat`. Resolve conflicts or assumptions with
the architect or the user before continuing.

## 4. Test → `test-engineer`

Brief: the plan's test section, the acceptance criteria, the changed files. Production bugs it
reports go back to the owning dev agent; then re-run the test-engineer on those areas.

## 5. Review → `code-reviewer` (when the feature is complete)

- Brief: the backlog item, the plan, the branch. Ask for `review-checklist`, `security-review`
  and `definition-of-done`.
- **Must fix**: send each to its owner, then ask the reviewer to re-check those findings only.
  Repeat until APPROVE.
- **Should fix**: fix unless there is a reason not to; record skipped ones for the user.

## 6. Document → `docs-sync`

Brief: added/moved/removed files and new ADRs. Ask for `update-codebase-tour` and
`update-adr-index`.

## 7. Close

- Confirm the Stop-hook checks are green (no blocking message) and the reviewer approved with
  the definition of done passing.
- **Gate 2: `sprint-review`** for the user: what was delivered, how to see it, review outcome,
  skipped findings, follow-ups.
- Propose a Conventional Commit message. Commit only when the user says so.
