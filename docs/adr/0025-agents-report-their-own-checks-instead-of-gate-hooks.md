# 0025. Agents report their own checks; no workflow gate hooks

- **Status**: Accepted; superseded in part by [ADR 0041](0041-lean-agent-team-and-on-demand-skills.md) (the scrum-master's duties
  here now belong to the `lead`)
- **Date**: 2026-11-28
- **Supersedes in part**: [ADR 0022](0022-token-budget-workflow-for-the-agent-team.md). Parts 1
  (progress record and session digest), 2 (review gate) and 3 (SubagentStop checks) are replaced.
  Parts 4 (context budget and its budget test), 5 (`devex-engineer` ownership) and 6 (concise
  writing) still stand.
- **Supersedes in part**: [ADR 0007](0007-claude-code-workspace.md), its Hooks section. The Stop
  hook that builds, lints and tests at turn end is removed. The PreToolUse guard and the
  PostToolUse formatter still stand, as does the rest of 0007.

## Context

ADR 0007 added a Stop hook that built, linted and tested the changed side at the end of every
turn. ADR 0022 added more hooks to control the token budget of the agent team:

- `review-gate` (PreToolUse on `Agent`) denied a `code-reviewer` or UX review until checks were
  green, required a `Review:` or `Re-check:` prefix, and forced Sonnet on re-checks.
- `record-agent-run` and `close-abandoned-runs` kept a per-branch progress store of subagent runs.
- `session-digest` injected a summary of that store at session start.
- `verify-on-stop` and `verify-subagent` ran build, lint and tests when the main session or a
  subagent stopped, and blocked until they were green.
- `hook-trace` recorded what the hooks did, for debugging them.

In practice these gates cost a lot of time and tokens. Every turn end and every subagent stop
ran a build and tests, often again right after the dev agent had just run them, and a red result
came back into the context as a blocking message. The hooks themselves also became a sizeable
codebase with its own tests, which people studying this repository had to read to understand the
workflow.

Meanwhile two other mechanisms already cover the same ground. Every subagent report has a
mandatory `Checks:` line (CLAUDE.md, Reporting), and the review loop in `feature-workflow` §5
puts a reviewer between the build and the commit. The user chose to rely on those.

## Decision

We remove the workflow gate hooks and keep only the two hooks that protect files:

- **Kept**: `guard-protected-files.mjs` (PreToolUse on edits: blocks secrets, generated output and
  lock files) and `format-file.mjs` (PostToolUse: formats the edited file). Both are registered in
  [`.claude/settings.json`](../../.claude/settings.json).
- **Removed**: `review-gate`, `record-agent-run`, `close-abandoned-runs`, `session-digest`,
  `verify-on-stop`, `verify-subagent`, the hook-trace store, and their tests. No hook runs at turn
  end or at subagent stop.
- **Dev and test agents check their own work.** They run the build, lint and tests for their side
  themselves and report the result under `Checks:`.
- **The scrum-master enforces the review preconditions by instruction.** Before a `Review:` brief
  it verifies that the build is complete and that the `Checks:` lines of the dev and test reports
  are green. It passes `model: "sonnet"` and `effort: "low"` on every `Re-check:` call itself, and
  it applies the two-re-check cap. See
  [`feature-workflow` §5](../../.claude/skills/feature-workflow/SKILL.md) and
  [`lead`](../../.claude/agents/lead.md).
- Session continuity after a usage-limit stop comes from `/clear` or a new session plus the
  working tree and git status, not from a progress digest.

## Alternatives considered

- **Keep all the hooks.** Deterministic enforcement, but the time and token cost at every turn end
  and subagent stop is what we are removing; the reporting contract plus the review loop catch the
  same problems with less machinery.
- **Keep only the review gate, drop the turn-end checks.** The gate still had to run or trust a
  check status, so it either kept the build cost or depended on the same reports the scrum-master
  can read itself. The model override is one argument the scrum-master can pass.
- **Run the turn-end checks only on the main session (the ADR 0007 Stop hook).** Cheaper than
  per-subagent checks, but it still repeats a build the dev agent just ran, and red results still
  land in the most expensive context.

## Consequences

- Positive:
  - Turns and subagent runs end without a hidden build and test run, saving time and tokens.
  - Far less hook code to maintain; the workflow is readable from CLAUDE.md, the agent files and
    `feature-workflow` alone.
  - No dependency on Claude Code hook input fields such as `tool_use_id` or `context_tokens`.
- Negative:
  - Green checks are no longer guaranteed by a machine. A dev agent can misreport `Checks:`, and
    the scrum-master can forget the Sonnet override or the re-check cap. The code-reviewer and the
    user at Gate 2 are the backstop.
  - An interrupted subagent run is no longer flagged at the next session start; partial edits must
    be found from `git status`.
  - Per-agent token use is no longer recorded.
- Now-historical references (left unedited, because accepted ADRs are not rewritten): ADR 0004
  line 33 and ADR 0006 line 36 name "the Stop hook" in their Enforcement lines, and ADR 0019
  line 20 says the Stop hook runs `dotnet test` after every backend change. Read these as "the
  dev or test agent runs it and reports it under `Checks:`".
- Enforcement: the `Checks:` line in every subagent report (CLAUDE.md, Reporting); the
  scrum-master's preconditions in `feature-workflow` §5; the code-reviewer's `definition-of-done`
  checklist; the remaining hook tests (`node --test ".claude/hooks/tests/*.test.mjs"`, including
  `workspace-budget.test.mjs`), run by `devex-engineer`.
