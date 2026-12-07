# 0007. Claude Code workspace: rules, subagents, skills and hooks

- **Status**: Superseded in part by [ADR 0022](0022-token-budget-workflow-for-the-agent-team.md);
  Hooks section superseded in part by [ADR 0025](0025-agents-report-their-own-checks-instead-of-gate-hooks.md)
  (the Stop hook is removed; the PreToolUse guard and PostToolUse formatter still stand);
  team and skills parts superseded in part by [ADR 0041](0041-lean-agent-team-and-on-demand-skills.md) (now five agents, skills loaded on demand)
- **Date**: 2026-11-26

## Context

Most code will be written with Claude Code. Quality must not depend on remembering to ask for
it: standards, design review and testing should happen by default, and the result must stay
readable for humans.

## Decision

- **`CLAUDE.md`**: short project map, commands and golden rules.
- **`.claude/rules/`**: the coding standards. Path-scoped rules (C#, Angular, agents, tests,
  docs) load only when matching files are touched; the architecture, no-shortcuts and git rules
  always apply. People read the same files.
- **A scrum team of agents** (`.claude/agents/`). The main session runs as `scrum-master`
  (Opus) via `"agent": "scrum-master"` in `.claude/settings.json`. It has no Edit/Write tools and
  may start only the specialist agents, so it orchestrates and never does the work itself.
  Specialists: `solution-architect` (Opus; designs, writes ADRs, no production code),
  `backend-dev` and `frontend-dev` (Sonnet), `ai-agent-engineer` (Opus), `test-engineer`
  (Sonnet, tests only), `code-reviewer` (Opus, read-only), `docs-sync` (Haiku, mechanical doc
  updates). Specialists have no Agent tool, so they cannot delegate further. Quality comes
  before cost: a role moves to a stronger model if results are weak.
- **Skills belong to agents** (`.claude/skills/`, 29 in total). Each skill is preloaded into
  exactly one agent through that agent's `skills:` list. Specialist skills also declare
  `context: fork` and `agent: <owner>`, so invoking one from anywhere runs it inside its owner.
  The scrum-master owns `refine-backlog-item`, `feature-workflow` (backlog item → plan → user
  approval → build → test → review at feature completion → docs → sprint review) and
  `sprint-review`. The full ownership table is in `CLAUDE.md`.
- **Hooks** (`.claude/hooks/`, Node scripts so they behave the same on every OS):
  - PreToolUse: block edits to secrets, generated output and lock files.
  - PostToolUse: format the edited file (fast, formatting only).
  - Stop: build/lint/test only the side (backend or frontend) whose source changed since the
    last green run, using a content fingerprint; docs-only changes trigger nothing. Failures
    block the turn; after three failed attempts in a row the problem goes back to the user.

## Alternatives considered

- **CLAUDE.md only**: one long file loaded for every task; rules get diluted.
- **Default main session that orchestrates by convention**: nothing stops it from editing code
  itself "just this once"; removing its editing tools makes delegation structural.
- **A hook that blocks main-session edits**: depends on hook input details; restricting the
  scrum-master's tools achieves the same more simply.
- **Build after every edit**: catches errors earlier but is slow and noisy mid-change.
- **Review after every change**: thorough but slow; we review at feature completion.

## Consequences

- Positive: consistent design and quality by default; the workflow itself is demonstrable.
- Negative: turns that change code end with a build/test run (tens of seconds).
- Enforcement: the hooks, the `definition-of-done` checklist, the code-reviewer subagent.
